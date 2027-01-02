using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure;
using Ecommerce.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class CheckoutController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IConfiguration _config;

    public CheckoutController(AppDbContext db, IConfiguration config)
    {
        _db = db;
        _config = config;
    }

    private bool ValidateCheckoutSecret()
    {
        var expected = _config["Checkout:Secret"] ?? _config["CHECKOUT_SECRET"] ?? Environment.GetEnvironmentVariable("CHECKOUT_SECRET");
        if (string.IsNullOrWhiteSpace(expected)) return true;
        var provided = Request.Headers["X-Checkout-Secret"].ToString();
        if (!string.IsNullOrWhiteSpace(provided) && provided == expected) return true;
        return User?.Identity?.IsAuthenticated == true;
    }

    private bool TryGetUserId(out Guid userId)
    {
        var idStr = User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirstValue("sub");
        return Guid.TryParse(idStr, out userId);
    }

    private static bool IsSchemaDrift(Exception ex, params string[] markers)
    {
        var text = ex.ToString();
        return markers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<bool?> TryCheckCouponUsageByDeviceAsync(Guid couponId, string? deviceKey)
    {
        var deviceHash = CouponsController.HashDeviceKey(deviceKey);
        if (string.IsNullOrWhiteSpace(deviceHash)) return false;

        try
        {
            return await _db.CouponUsages.AnyAsync(x => x.CouponId == couponId && x.DeviceKeyHash == deviceHash);
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation 'CouponUsages' does not exist", "Invalid object name 'CouponUsages'"))
        {
            return null;
        }
    }

    private async Task<bool?> TryCheckCouponUsageByUserAsync(Guid couponId, Guid userId)
    {
        try
        {
            return await _db.CouponUsages.AnyAsync(x => x.CouponId == couponId && x.UserId == userId);
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation 'CouponUsages' does not exist", "Invalid object name 'CouponUsages'"))
        {
            return null;
        }
    }

    private bool CanPersistCouponUsage()
    {
        try
        {
            return _db.Database.IsNpgsql();
        }
        catch
        {
            return true;
        }
    }

    private void TryAttachCouponUsage(Coupon? coupon, Guid? userId, Guid orderId, string? deviceKey)
    {
        if (coupon == null || !CanPersistCouponUsage()) return;

        try
        {
            _db.CouponUsages.Add(new CouponUsage
            {
                CouponId = coupon.Id,
                UserId = userId,
                OrderId = orderId,
                // بدون معرف جهاز نستخدم رقم الطلب، لأن الفهرس يمنع تكرار نفس القيمة لنفس الكوبون
                DeviceKeyHash = CouponsController.HashDeviceKey(string.IsNullOrWhiteSpace(deviceKey) ? $"order:{orderId}" : deviceKey)
            });
        }
        catch
        {
            // ignore local model issues; coupon itself will still be counted.
        }
    }

    private async Task<(Coupon? coupon, decimal discountIqd, decimal discountUsd, IActionResult? error)> ResolveCouponAsync(string? code, decimal subtotalIqd, decimal subtotalUsd, Guid? userId = null, string? deviceKey = null, IReadOnlyCollection<(Product Product, int Quantity)>? lines = null)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized)) return (null, 0m, 0m, null);

        var coupon = await _db.Coupons.FirstOrDefaultAsync(x => x.Code == normalized);
        if (coupon == null || !coupon.IsActive)
            return (null, 0m, 0m, BadRequest(new { message = "Coupon is invalid" }));

        var now = DateTime.UtcNow;
        if (coupon.StartsAtUtc.HasValue && coupon.StartsAtUtc.Value > now)
            return (null, 0m, 0m, BadRequest(new { message = "Coupon is not active yet" }));
        if (coupon.EndsAtUtc.HasValue && coupon.EndsAtUtc.Value < now)
            return (null, 0m, 0m, BadRequest(new { message = "Coupon expired" }));
        if (coupon.MaxUses.HasValue && coupon.UsedCount >= coupon.MaxUses.Value)
            return (null, 0m, 0m, BadRequest(new { message = "Coupon usage limit reached" }));

        // كوبون متجر واحد: الخصم والحد الأدنى على منتجات هذا المتجر فقط، حتى لو الطلب بيه متاجر ثانية.
        var couponLines = lines?.Where(l => coupon.MarketId == null || l.Product.MarketId == coupon.MarketId).ToList();
        var eligibleIqd = subtotalIqd;
        if (coupon.MarketId is Guid storeId)
        {
            if (couponLines is null || couponLines.Count == 0)
                return (null, 0m, 0m, BadRequest(new { message = await CouponsController.StoreOnlyMessageAsync(_db, storeId) }));
            // نسبة منتجات المتجر من المجموع. بالسلة تساوي مجموعها نفسه، وبالبكج حصتها من سعر البكج.
            decimal Worth(IEnumerable<(Product Product, int Quantity)> ls) => ls.Sum(l => ProductPricing.FinalIqd(l.Product) * l.Quantity);
            var all = Worth(lines!);
            eligibleIqd = all > 0m ? Math.Round(subtotalIqd * Worth(couponLines) / all, 2) : 0m;
        }
        if (eligibleIqd < coupon.MinimumOrderIqd)
            return (null, 0m, 0m, BadRequest(new { message = "Minimum order not reached", minimumOrderIqd = coupon.MinimumOrderIqd }));

        if (couponLines != null && couponLines.Any(l => !l.Product.IsCouponAllowed))
            return (null, 0m, 0m, BadRequest(new { message = "Coupon cannot be applied to one or more products" }));

        var usedByDevice = await TryCheckCouponUsageByDeviceAsync(coupon.Id, deviceKey);
        if (usedByDevice == true)
            return (null, 0m, 0m, BadRequest(new { message = "Coupon already used on this device" }));

        if (userId.HasValue)
        {
            var usedByUser = await TryCheckCouponUsageByUserAsync(coupon.Id, userId.Value);
            if (usedByUser == true)
                return (null, 0m, 0m, BadRequest(new { message = "Coupon already used by this account" }));
        }

        var percentDiscountIqd = coupon.DiscountPercent > 0 ? Math.Round(eligibleIqd * coupon.DiscountPercent / 100m, 2) : 0m;
        var fixedDiscountIqd = coupon.FixedDiscountIqd > 0 ? coupon.FixedDiscountIqd : 0m;
        var discountIqd = Math.Min(eligibleIqd, Math.Max(percentDiscountIqd, fixedDiscountIqd));

        var discountUsd = subtotalIqd > 0m ? Math.Round(subtotalUsd * (discountIqd / subtotalIqd), 2) : 0m;
        return (coupon, discountIqd, discountUsd, null);
    }

    private static int CalculatePoints(decimal totalIqd)
    {
        if (totalIqd <= 0) return 0;
        return (int)Math.Floor(totalIqd / 1000m); // نقطة لكل 1000 د.ع
    }

    private static decimal CleanMoney(decimal value) => value < 0 ? 0 : Math.Round(value, 2);

    [HttpPost("products")]
    public async Task<IActionResult> CheckoutProduct([FromBody] CheckoutProductRequest req)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized("Invalid token");
        var product = await _db.Products.OnSale(_db).FirstOrDefaultAsync(p => p.Id == req.ProductId);
        if (product == null) return NotFound("Product not found");

        var qty = req.Quantity <= 0 ? 1 : req.Quantity;
        if (qty > 50) return BadRequest("Quantity too large");
        if (product.StockQuantity < qty) return BadRequest(new { message = "Insufficient stock", available = product.StockQuantity });

        // السعر بعد خصم المنتج، نفس السعر المعروض للزبون.
        var unitPriceUsd = ProductPricing.FinalUsd(product);
        var unitPriceIqd = ProductPricing.FinalIqd(product);
        var subtotalUsd = unitPriceUsd * qty;
        var subtotalIqd = unitPriceIqd * qty;
        var couponResult = await ResolveCouponAsync(req.CouponCode, subtotalIqd, subtotalUsd, userId, req.DeviceKey, new[] { (product, qty) });
        if (couponResult.error != null) return couponResult.error;

        var order = new Order
        {
            UserId = userId,
            Status = "PendingSale",
            SubtotalUsd = subtotalUsd,
            SubtotalIqd = subtotalIqd,
            DiscountAmountUsd = couponResult.discountUsd,
            DiscountAmountIqd = couponResult.discountIqd,
            CouponCode = couponResult.coupon?.Code,
            DeliveryFeeIqd = CleanMoney(req.DeliveryFeeIqd),
            CustomerNote = req.CustomerNote?.Trim(),
            TotalUsd = Math.Max(0m, subtotalUsd - couponResult.discountUsd),
            TotalIqd = Math.Max(0m, subtotalIqd - couponResult.discountIqd + CleanMoney(req.DeliveryFeeIqd))
        };

        order.Items.Add(new OrderItem
        {
            ItemType = "DigitalProduct",
            ProductId = product.Id,
            UnitPriceUsd = unitPriceUsd,
            Quantity = qty,
            LineTotalUsd = subtotalUsd,
            UnitPriceIqd = unitPriceIqd,
            LineTotalIqd = subtotalIqd
        });

        var payment = new Payment
        {
            Order = order,
            Provider = "Mock",
            Status = "Pending",
            ProviderRef = $"MOCK-{Guid.NewGuid():N}",
            AmountUsd = order.TotalUsd,
            AmountIqd = order.TotalIqd
        };

        order.Payments.Add(payment);
        if (couponResult.coupon != null)
        {
            couponResult.coupon.UsedCount += 1;
            TryAttachCouponUsage(couponResult.coupon, userId, order.Id, req.DeviceKey);
        }

        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation \"CouponUsages\" does not exist", "Invalid object name 'CouponUsages'"))
        {
            foreach (var entry in _db.ChangeTracker.Entries<CouponUsage>().ToList())
            {
                entry.State = EntityState.Detached;
            }
            await _db.SaveChangesAsync();
        }

        return Ok(new
        {
            orderId = order.Id,
            status = order.Status,
            subtotalIqd = order.SubtotalIqd,
            discountAmountIqd = order.DiscountAmountIqd,
            amountUsd = order.TotalUsd,
            amountIqd = order.TotalIqd,
            couponCode = order.CouponCode,
            deliveryFeeIqd = order.DeliveryFeeIqd,
            customerNote = order.CustomerNote,
            pointsEarned = CalculatePoints(order.TotalIqd),
            payment = new { payment.Id, payment.Provider, payment.Status, payment.ProviderRef }
        });
    }

    [HttpPost("cart")]
    public async Task<IActionResult> CheckoutCart([FromBody] CheckoutCartRequest req)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized("Invalid token");
        if (req?.Items == null || req.Items.Count == 0) return BadRequest("Cart is empty");
        if (req.Items.Count > 50) return BadRequest("Too many items");

        var items = req.Items.Where(i => i.ProductId != Guid.Empty).Select(i => new { i.ProductId, Quantity = i.Quantity <= 0 ? 1 : i.Quantity }).ToList();
        if (items.Count == 0) return BadRequest("Cart is empty");
        if (items.Any(i => i.Quantity > 50)) return BadRequest("Quantity too large");

        var productIds = items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.OnSale(_db).Where(p => productIds.Contains(p.Id)).ToListAsync();
        if (products.Count != productIds.Count) return NotFound("One or more products not found");

        var insufficient = items.Select(i => new { item = i, product = products.First(x => x.Id == i.ProductId) }).FirstOrDefault(x => x.product.StockQuantity < x.item.Quantity);
        if (insufficient != null) return BadRequest(new { message = "Insufficient stock", productId = insufficient.product.Id, available = insufficient.product.StockQuantity });

        var order = new Order { UserId = userId, Status = "PendingSale", TotalUsd = 0, TotalIqd = 0 };
        decimal subtotalUsd = 0m;
        decimal subtotalIqd = 0m;

        foreach (var i in items)
        {
            var p = products.First(x => x.Id == i.ProductId);
            var unitPriceUsd = ProductPricing.FinalUsd(p);
            var unitPriceIqd = ProductPricing.FinalIqd(p);
            var lineTotalUsd = unitPriceUsd * i.Quantity;
            var lineTotalIqd = unitPriceIqd * i.Quantity;
            subtotalUsd += lineTotalUsd;
            subtotalIqd += lineTotalIqd;

            order.Items.Add(new OrderItem
            {
                ItemType = "DigitalProduct",
                ProductId = p.Id,
                UnitPriceUsd = unitPriceUsd,
                Quantity = i.Quantity,
                LineTotalUsd = lineTotalUsd,
                UnitPriceIqd = unitPriceIqd,
                LineTotalIqd = lineTotalIqd
            });
        }

        var couponResult = await ResolveCouponAsync(req.CouponCode, subtotalIqd, subtotalUsd, userId, req.DeviceKey, items.Select(i => (products.First(p => p.Id == i.ProductId), i.Quantity)).ToList());
        if (couponResult.error != null) return couponResult.error;

        order.SubtotalUsd = subtotalUsd;
        order.SubtotalIqd = subtotalIqd;
        order.DiscountAmountUsd = couponResult.discountUsd;
        order.DiscountAmountIqd = couponResult.discountIqd;
        order.CouponCode = couponResult.coupon?.Code;
        order.DeliveryFeeIqd = CleanMoney(req.DeliveryFeeIqd);
        order.CustomerNote = req.CustomerNote?.Trim() is { Length: > 1000 } note ? note[..1000] : req.CustomerNote?.Trim();
        order.TotalUsd = Math.Max(0m, subtotalUsd - couponResult.discountUsd);
        order.TotalIqd = Math.Max(0m, subtotalIqd - couponResult.discountIqd + order.DeliveryFeeIqd);

        var payment = new Payment
        {
            Order = order,
            Provider = "Mock",
            Status = "Pending",
            ProviderRef = $"MOCK-{Guid.NewGuid():N}",
            AmountUsd = order.TotalUsd,
            AmountIqd = order.TotalIqd
        };

        order.Payments.Add(payment);
        if (couponResult.coupon != null)
        {
            couponResult.coupon.UsedCount += 1;
            TryAttachCouponUsage(couponResult.coupon, userId, order.Id, req.DeviceKey);
        }
        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation \"CouponUsages\" does not exist", "Invalid object name 'CouponUsages'"))
        {
            foreach (var entry in _db.ChangeTracker.Entries<CouponUsage>().ToList())
            {
                entry.State = EntityState.Detached;
            }
            await _db.SaveChangesAsync();
        }

        return Ok(new
        {
            orderId = order.Id,
            status = order.Status,
            subtotalIqd = order.SubtotalIqd,
            discountAmountIqd = order.DiscountAmountIqd,
            amountUsd = order.TotalUsd,
            amountIqd = order.TotalIqd,
            couponCode = order.CouponCode,
            deliveryFeeIqd = order.DeliveryFeeIqd,
            customerNote = order.CustomerNote,
            pointsEarned = CalculatePoints(order.TotalIqd),
            items = order.Items.Select(x => new { x.ProductId, x.Quantity, x.UnitPriceIqd, x.LineTotalIqd, x.UnitPriceUsd, x.LineTotalUsd }).ToList(),
            payment = new { payment.Id, payment.Provider, payment.Status, payment.ProviderRef }
        });
    }

    [Authorize]
    [HttpPost("cart/whatsapp")]
    public async Task<IActionResult> CheckoutCartWhatsApp([FromBody] CheckoutCartRequest req)
    {
        if (req == null || req.Items == null || req.Items.Count == 0)
            return BadRequest(new { message = "Cart is empty" });
        if (!ValidateCheckoutSecret())
            return Unauthorized(new { message = "Invalid checkout secret" });
        if (!TryGetUserId(out var userId))
            return Unauthorized(new { message = "Unauthorized" });

        req.Items = req.Items.Where(i => i.ProductId != Guid.Empty).Select(i => new CheckoutCartItem { ProductId = i.ProductId, Quantity = Math.Max(1, i.Quantity) }).ToList();
        if (req.Items.Count == 0) return BadRequest(new { message = "Cart is empty" });

        var productIds = req.Items.Select(i => i.ProductId).Distinct().ToList();
        var products = await _db.Products.OnSale(_db).Include(p => p.Images).Where(p => productIds.Contains(p.Id)).ToListAsync();
        if (products.Count != productIds.Count)
            return BadRequest(new { message = "بعض منتجات السلة لم تعد متوفرة. احذفها من السلة وحاول مرة أخرى.", missing = productIds.Except(products.Select(p => p.Id)) });

        var insufficient = req.Items.Select(i => new { item = i, product = products.FirstOrDefault(x => x.Id == i.ProductId) }).FirstOrDefault(x => x.product != null && x.product.StockQuantity < x.item.Quantity);
        if (insufficient != null) return BadRequest(new { message = "Insufficient stock", productId = insufficient.product!.Id, available = insufficient.product.StockQuantity });

        var order = new Order
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            Status = "PendingSale",
            CreatedAt = DateTime.UtcNow,
            Items = new List<OrderItem>(),
            Payments = new List<Payment>()
        };

        decimal subtotalIqd = 0, subtotalUsd = 0;
        foreach (var i in req.Items)
        {
            var p = products.FirstOrDefault(x => x.Id == i.ProductId);
            if (p == null) continue;
            var unitPriceUsd = ProductPricing.FinalUsd(p);
            var unitPriceIqd = ProductPricing.FinalIqd(p);
            var lineTotalUsd = unitPriceUsd * i.Quantity;
            var lineTotalIqd = unitPriceIqd * i.Quantity;
            subtotalUsd += lineTotalUsd;
            subtotalIqd += lineTotalIqd;
            order.Items.Add(new OrderItem
            {
                Id = Guid.NewGuid(),
                ItemType = "Product",
                ProductId = p.Id,
                Quantity = i.Quantity,
                UnitPriceUsd = unitPriceUsd,
                LineTotalUsd = lineTotalUsd,
                UnitPriceIqd = unitPriceIqd,
                LineTotalIqd = lineTotalIqd
            });
        }

        var couponResult = await ResolveCouponAsync(req.CouponCode, subtotalIqd, subtotalUsd, userId, req.DeviceKey, req.Items.Select(i => (products.First(p => p.Id == i.ProductId), i.Quantity)).ToList());
        if (couponResult.error != null) return couponResult.error;

        order.SubtotalUsd = subtotalUsd;
        order.SubtotalIqd = subtotalIqd;
        order.DiscountAmountUsd = couponResult.discountUsd;
        order.DiscountAmountIqd = couponResult.discountIqd;
        order.CouponCode = couponResult.coupon?.Code;
        order.DeliveryFeeIqd = CleanMoney(req.DeliveryFeeIqd);
        order.CustomerNote = req.CustomerNote?.Trim() is { Length: > 1000 } note ? note[..1000] : req.CustomerNote?.Trim();
        order.TotalUsd = Math.Max(0m, subtotalUsd - couponResult.discountUsd);
        order.TotalIqd = Math.Max(0m, subtotalIqd - couponResult.discountIqd + order.DeliveryFeeIqd);

        var payment = new Payment
        {
            Order = order,
            Provider = "WhatsApp",
            Status = "Pending",
            ProviderRef = $"WA-{Guid.NewGuid():N}",
            AmountUsd = order.TotalUsd,
            AmountIqd = order.TotalIqd
        };

        order.Payments.Add(payment);
        if (couponResult.coupon != null)
        {
            couponResult.coupon.UsedCount += 1;
            TryAttachCouponUsage(couponResult.coupon, userId, order.Id, req.DeviceKey);
        }
        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation \"CouponUsages\" does not exist", "Invalid object name 'CouponUsages'"))
        {
            foreach (var entry in _db.ChangeTracker.Entries<CouponUsage>().ToList())
            {
                entry.State = EntityState.Detached;
            }
            await _db.SaveChangesAsync();
        }

        return Ok(new { orderId = order.Id, status = order.Status, couponCode = order.CouponCode, discountAmountIqd = order.DiscountAmountIqd, deliveryFeeIqd = order.DeliveryFeeIqd, customerNote = order.CustomerNote, pointsEarned = CalculatePoints(order.TotalIqd), amountIqd = order.TotalIqd });
    }


    [HttpPost("packages")]
    public async Task<IActionResult> CheckoutPackage([FromBody] CheckoutPackageRequest req)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized("Invalid token");
        var qty = req.Quantity <= 0 ? 1 : req.Quantity;
        if (qty > 20) return BadRequest(new { message = "Quantity too large" });

        var package = await _db.ProductPackages
            .Include(x => x.Items).ThenInclude(i => i.Product)
            .FirstOrDefaultAsync(x => x.Id == req.PackageId && x.IsPublished);

        if (package == null) return NotFound(new { message = "Package not found" });
        if (package.Items.Count == 0) return BadRequest(new { message = "Package has no products" });

        var bad = package.Items.FirstOrDefault(i => i.Product == null || !i.Product.IsPublished || i.Product.StockQuantity < i.Quantity * qty);
        var productIds = package.Items.Select(i => i.ProductId).ToList();
        if (await _db.Products.OnSale(_db).CountAsync(p => productIds.Contains(p.Id)) != productIds.Distinct().Count())
            return BadRequest(new { message = "Package is not available" });
        if (bad != null)
        {
            return BadRequest(new
            {
                message = "Package is not available",
                productId = bad.ProductId,
                productTitle = bad.Product?.Title,
                required = bad.Quantity * qty,
                available = bad.Product?.StockQuantity ?? 0
            });
        }

        var subtotalIqd = package.FinalPriceIqd * qty;
        var subtotalUsd = 0m;
        var couponResult = await ResolveCouponAsync(req.CouponCode, subtotalIqd, subtotalUsd, userId, req.DeviceKey, package.Items.Select(i => (i.Product!, i.Quantity * qty)).ToList());
        if (couponResult.error != null) return couponResult.error;

        var order = new Order
        {
            UserId = userId,
            Status = "PendingSale",
            SubtotalIqd = subtotalIqd,
            SubtotalUsd = subtotalUsd,
            DiscountAmountIqd = couponResult.discountIqd,
            DiscountAmountUsd = 0m,
            CouponCode = couponResult.coupon?.Code,
            DeliveryFeeIqd = 0m,
            CustomerNote = req.CustomerNote?.Trim(),
            AdminNote = $"طلب بكج: {(string.IsNullOrWhiteSpace(package.NameAr) ? package.NameEn : package.NameAr)}",
            TotalIqd = Math.Max(0m, subtotalIqd - couponResult.discountIqd),
            TotalUsd = 0m
        };

        foreach (var item in package.Items.OrderBy(i => i.SortOrder))
        {
            var p = item.Product!;
            var totalQty = item.Quantity * qty;
            order.Items.Add(new OrderItem
            {
                ItemType = "ProductPackage",
                ProductId = p.Id,
                Quantity = totalQty,
                UnitPriceIqd = 0m,
                LineTotalIqd = 0m,
                UnitPriceUsd = 0m,
                LineTotalUsd = 0m
            });
        }

        var payment = new Payment
        {
            Order = order,
            Provider = "Package",
            Status = "Pending",
            ProviderRef = $"PKG-{Guid.NewGuid():N}",
            AmountUsd = order.TotalUsd,
            AmountIqd = order.TotalIqd
        };
        order.Payments.Add(payment);

        if (couponResult.coupon != null)
        {
            couponResult.coupon.UsedCount += 1;
            TryAttachCouponUsage(couponResult.coupon, userId, order.Id, req.DeviceKey);
        }

        _db.Orders.Add(order);
        await _db.SaveChangesAsync();

        return Ok(new
        {
            orderId = order.Id,
            status = order.Status,
            packageId = package.Id,
            packageSlug = package.Slug,
            subtotalIqd = order.SubtotalIqd,
            discountAmountIqd = order.DiscountAmountIqd,
            amountIqd = order.TotalIqd,
            pointsEarned = CalculatePoints(order.TotalIqd)
        });
    }

    [HttpPost("services")]
    public async Task<IActionResult> CheckoutService([FromBody] CheckoutServiceRequest req)
    {
        if (!TryGetUserId(out var userId)) return Unauthorized("Invalid token");

        var sr = await _db.ServiceRequests.Include(x => x.Package).Include(x => x.Service).FirstOrDefaultAsync(x => x.Id == req.ServiceRequestId && x.UserId == userId);
        if (sr == null) return NotFound("ServiceRequest not found");
        if (sr.Status != "PendingPayment") return BadRequest("ServiceRequest is not pending payment");

        var priceUsd = sr.Package.PriceUsd;
        var priceIqd = sr.Package.PriceIqd > 0 ? sr.Package.PriceIqd : sr.Package.PriceUsd;

        var order = new Order
        {
            UserId = userId,
            Status = "PendingSale",
            SubtotalUsd = priceUsd,
            SubtotalIqd = priceIqd,
            TotalUsd = priceUsd,
            TotalIqd = priceIqd
        };

        order.Items.Add(new OrderItem
        {
            ItemType = "Service",
            ServiceId = sr.ServiceId,
            PackageId = sr.PackageId,
            ServiceRequestId = sr.Id,
            UnitPriceUsd = priceUsd,
            Quantity = 1,
            LineTotalUsd = priceUsd,
            UnitPriceIqd = priceIqd,
            LineTotalIqd = priceIqd
        });

        var payment = new Payment
        {
            Order = order,
            Provider = "Mock",
            Status = "Pending",
            ProviderRef = $"MOCK-{Guid.NewGuid():N}",
            AmountUsd = order.TotalUsd,
            AmountIqd = order.TotalIqd
        };

        order.Payments.Add(payment);
        _db.Orders.Add(order);
        try
        {
            await _db.SaveChangesAsync();
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation \"CouponUsages\" does not exist", "Invalid object name 'CouponUsages'"))
        {
            foreach (var entry in _db.ChangeTracker.Entries<CouponUsage>().ToList())
            {
                entry.State = EntityState.Detached;
            }
            await _db.SaveChangesAsync();
        }

        return Ok(new { orderId = order.Id, status = order.Status, amountUsd = order.TotalUsd, amountIqd = order.TotalIqd, service = new { sr.Id, sr.Service.Title, package = sr.Package.Name }, payment = new { payment.Id, payment.Provider, payment.Status, payment.ProviderRef } });
    }
}

public class CheckoutProductRequest
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; } = 1;
    public string? CouponCode { get; set; }
    public string? DeviceKey { get; set; }
    public decimal DeliveryFeeIqd { get; set; } = 0m;
    public string? CustomerNote { get; set; }
}

public class CheckoutCartRequest
{
    public List<CheckoutCartItem> Items { get; set; } = new();
    public string? CouponCode { get; set; }
    public string? DeviceKey { get; set; }
    public decimal DeliveryFeeIqd { get; set; } = 0m;
    public string? CustomerNote { get; set; }
}

public class CheckoutCartItem
{
    public Guid ProductId { get; set; }
    public int Quantity { get; set; } = 1;
}

public class CheckoutServiceRequest
{
    public Guid ServiceRequestId { get; set; }
}

public class CheckoutPackageRequest
{
    public Guid PackageId { get; set; }
    public int Quantity { get; set; } = 1;
    public string? CouponCode { get; set; }
    public string? DeviceKey { get; set; }
    public string? CustomerNote { get; set; }
}
