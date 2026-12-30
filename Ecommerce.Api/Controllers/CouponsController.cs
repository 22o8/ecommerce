using System.Security.Cryptography;
using System.Text;
using Ecommerce.Api.Infrastructure;
using Ecommerce.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CouponsController : ControllerBase
{
    private readonly AppDbContext _db;
    public CouponsController(AppDbContext db)
    {
        _db = db;
    }

    private static bool IsSchemaDrift(Exception ex, params string[] markers)
    {
        var text = ex.ToString();
        return markers.Any(m => text.Contains(m, StringComparison.OrdinalIgnoreCase));
    }

    private async Task<bool?> TryCheckDeviceUsageAsync(Guid couponId, string? deviceKey)
    {
        var deviceHash = HashDeviceKey(deviceKey);
        if (string.IsNullOrWhiteSpace(deviceHash)) return false;

        try
        {
            return await _db.CouponUsages.AsNoTracking().AnyAsync(x => x.CouponId == couponId && x.DeviceKeyHash == deviceHash);
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "CouponUsages", "relation 'CouponUsages' does not exist", "Invalid object name 'CouponUsages'"))
        {
            return null;
        }
    }

    private async Task<bool?> TryCheckProductEligibilityAsync(List<Guid> ids)
    {
        if (ids.Count == 0) return false;

        try
        {
            return await _db.Products.AsNoTracking().AnyAsync(x => ids.Contains(x.Id) && !x.IsCouponAllowed);
        }
        catch (Exception ex) when (IsSchemaDrift(ex, "IsCouponAllowed", "column 'IsCouponAllowed' does not exist", "Invalid column name 'IsCouponAllowed'"))
        {
            return null;
        }
    }

    [HttpGet("validate")]
    [Microsoft.AspNetCore.RateLimiting.EnableRateLimiting("public-write")]
    public async Task<IActionResult> Validate([FromQuery] string code, [FromQuery] decimal subtotalIqd = 0, [FromQuery] string? deviceKey = null, [FromQuery] string? productIds = null, [FromQuery] string? items = null)
    {
        var normalized = (code ?? string.Empty).Trim().ToUpperInvariant();
        if (string.IsNullOrWhiteSpace(normalized)) return BadRequest(new { message = "Coupon code is required" });

        var coupon = await _db.Coupons.AsNoTracking().FirstOrDefaultAsync(x => x.Code == normalized);
        if (coupon == null || !coupon.IsActive) return NotFound(new { message = "Coupon not found" });

        var now = DateTime.UtcNow;
        var subtotalForCoupon = subtotalIqd;
        if (coupon.StartsAtUtc.HasValue && coupon.StartsAtUtc.Value > now)
            return BadRequest(new { message = "Coupon is not active yet" });
        if (coupon.EndsAtUtc.HasValue && coupon.EndsAtUtc.Value < now)
            return BadRequest(new { message = "Coupon expired" });
        if (coupon.MaxUses.HasValue && coupon.UsedCount >= coupon.MaxUses.Value)
            return BadRequest(new { message = "Coupon usage limit reached" });

        var ids = ParseProductIds(productIds);
        if (coupon.MarketId is Guid storeId)
        {
            // كوبون متجر واحد: الخصم والحد الأدنى على منتجات هذا المتجر فقط، بأسعار السيرفر.
            var quantities = ParseItems(items);
            var wanted = quantities.Keys.Union(ids).ToList();
            var inStore = await _db.Products.AsNoTracking().OnSale(_db).Where(p => wanted.Contains(p.Id) && p.MarketId == storeId).ToListAsync();
            if (inStore.Count == 0) return BadRequest(new { message = await StoreOnlyMessageAsync(_db, storeId) });
            subtotalForCoupon = inStore.Sum(p => ProductPricing.FinalIqd(p) * quantities.GetValueOrDefault(p.Id, 1));
            ids = inStore.Select(p => p.Id).ToList();
        }
        if (subtotalForCoupon < coupon.MinimumOrderIqd)
            return BadRequest(new { message = "Minimum order not reached", minimumOrderIqd = coupon.MinimumOrderIqd });

        var usedByDevice = await TryCheckDeviceUsageAsync(coupon.Id, deviceKey);
        if (usedByDevice == true) return BadRequest(new { message = "Coupon already used on this device" });

        var disallowedExists = await TryCheckProductEligibilityAsync(ids);
        if (disallowedExists == true) return BadRequest(new { message = "Coupon cannot be applied to one or more products" });

        var percentDiscount = coupon.DiscountPercent > 0 ? Math.Round(subtotalForCoupon * coupon.DiscountPercent / 100m, 2) : 0m;
        var fixedDiscount = coupon.FixedDiscountIqd > 0 ? coupon.FixedDiscountIqd : 0m;
        var discountAmountIqd = Math.Min(subtotalForCoupon, Math.Max(percentDiscount, fixedDiscount));
        var totalIqd = Math.Max(0m, subtotalIqd - discountAmountIqd);

        return Ok(new
        {
            valid = true,
            code = coupon.Code,
            title = coupon.Title,
            discountPercent = coupon.DiscountPercent,
            fixedDiscountIqd = coupon.FixedDiscountIqd,
            discountAmountIqd,
            totalIqd,
            minimumOrderIqd = coupon.MinimumOrderIqd,
            startsAtUtc = coupon.StartsAtUtc,
            endsAtUtc = coupon.EndsAtUtc
        });
    }

    public static async Task<string> StoreOnlyMessageAsync(AppDbContext db, Guid marketId)
    {
        var store = await db.Markets.AsNoTracking().Where(m => m.Id == marketId).Select(m => m.StoreName == "" ? m.NameAr : m.StoreName).FirstOrDefaultAsync();
        return $"هذا الكوبون خاص بمتجر {store}. ضيف منتج من هذا المتجر حتى تستخدمه.";
    }

    /// <summary>"معرّف:كمية,معرّف:كمية"</summary>
    private static Dictionary<Guid, int> ParseItems(string? items)
    {
        var result = new Dictionary<Guid, int>();
        foreach (var part in (items ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var pair = part.Split(':');
            if (pair.Length == 2 && Guid.TryParse(pair[0], out var id) && int.TryParse(pair[1], out var qty))
                result[id] = result.GetValueOrDefault(id) + Math.Clamp(qty, 1, 50);
        }
        return result;
    }

    private static List<Guid> ParseProductIds(string? productIds)
    {
        if (string.IsNullOrWhiteSpace(productIds)) return new List<Guid>();
        return productIds.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => Guid.TryParse(x, out var id) ? id : Guid.Empty)
            .Where(x => x != Guid.Empty)
            .Distinct()
            .ToList();
    }

    public static string HashDeviceKey(string? value)
    {
        var raw = (value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        using var sha = SHA256.Create();
        var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
        return Convert.ToHexString(bytes);
    }
}
