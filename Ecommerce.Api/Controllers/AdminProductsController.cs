using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure.Auth;
using Ecommerce.Api.Infrastructure.Data;
using Ecommerce.Api.Infrastructure.Storage;
using Ecommerce.Api.Infrastructure.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SixLabors.ImageSharp.Processing;
using SixLabors.ImageSharp.Formats.Webp;
using SixLabors.ImageSharp;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/admin/products")]
[Authorize(Roles = AdminScope.Roles)]
public class AdminProductsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IObjectStorage _storage;
    private readonly AdminScope _scope;

    public AdminProductsController(AppDbContext db, IObjectStorage storage, AdminScope scope)
    {
        _scope = scope;
        _db = db;
        _storage = storage;
    }

    // ============================
    // CRUD (Admin)
    // ============================

    [HttpGet]
    public async Task<IActionResult> GetAll([FromQuery] string? market = null)
    {
        try
        {
            var marketId = await _scope.MarketForListAsync(market);
            var items = await _scope.Products()
                .AsNoTracking()
                .Where(p => marketId == null || p.MarketId == marketId)
                .OrderByDescending(p => p.CreatedAt)
                .Select(p => new
                {
                    p.Id,
                    p.Title,
                    p.Slug,
                    p.PriceIqd,
                    p.DiscountPercent,
                    p.PriceUsd,
                    p.IsPublished,
                    p.IsFeatured,
                    p.Brand,
                    p.Category,
                    p.SubCategory,
                    p.ProblemCategory,
                    p.ProblemSubCategory,
                    p.StockQuantity,
                    p.LowStockThreshold,
                    p.IsCouponAllowed,
                    p.CreatedAt,
                    market = _db.Markets.Where(m => m.Id == p.MarketId).Select(m => m.Code).FirstOrDefault(),
                    imagesCount = p.Images.Count()
                })
                .ToListAsync();

            return Ok(items);
        }
        catch (Exception ex)
        {
            return StatusCode(500, new { error = "Internal Server Error", message = ex.Message });
        }
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> GetById([FromRoute] Guid id)
    {
        var p = await _scope.Products()
            .AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.Id,
                x.Title,
                x.Slug,
                x.Description,
                x.PriceIqd,
                x.DiscountPercent,
                x.PriceUsd,
                x.IsPublished,
                x.IsFeatured,
                x.Brand,
                x.Category,
                x.SubCategory,
                x.ProblemCategory,
                x.ProblemSubCategory,
                x.StockQuantity,
                x.LowStockThreshold,
                x.IsCouponAllowed,
                x.CreatedAt,
                market = _db.Markets.Where(m => m.Id == x.MarketId).Select(m => m.Code).FirstOrDefault(),
                x.RatingAvg,
                x.RatingCount,
                images = x.Images
                    .OrderBy(i => i.SortOrder)
                    .ThenBy(i => i.CreatedAt)
                    .Select(i => new { i.Id, i.Url, i.Alt, i.SortOrder })
                    .ToList()
            })
            .FirstOrDefaultAsync();

        if (p == null) return NotFound(new { message = "Product not found" });
        return Ok(p);
    }

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] UpsertProductRequest req, [FromQuery] string? market = null)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        if (await _scope.MarketForCreateAsync(market) is not Guid marketId)
            return StatusCode(403, new { message = AdminScope.Denied });

        var brandSlug = NormalizeSlug(req.Brand);
        if (string.IsNullOrWhiteSpace(brandSlug))
            return BadRequest(new { message = "Brand is required" });

        var brandOk = await _db.Brands.AsNoTracking().AnyAsync(b => b.IsActive && b.MarketId == marketId && b.Slug.ToLower() == brandSlug);
        if (!brandOk)
            return BadRequest(new { message = "Invalid brand" });

        var slug = NormalizeSlug(req.Slug);
        if (string.IsNullOrWhiteSpace(slug))
            slug = Slugify(req.Title);

        var exists = await _db.Products.AnyAsync(x => x.Slug.ToLower() == slug);
        if (exists) return BadRequest(new { message = "Slug already exists" });

        var regularSelection = await ValidateCategorySelectionAsync(marketId, "regular", req.Category, req.SubCategory, required: true);
        if (!regularSelection.Ok) return BadRequest(new { message = regularSelection.Message });

        var problemSelection = await ValidateCategorySelectionAsync(marketId, "problem", req.ProblemCategory, req.ProblemSubCategory, required: false);
        if (!problemSelection.Ok) return BadRequest(new { message = problemSelection.Message });

        if (!await _scope.CanUseCategoryAsync(marketId, regularSelection.CategoryKey))
            return StatusCode(403, new { message = AdminScope.Denied });

        var p = new Product
        {
            Id = Guid.NewGuid(),
            MarketId = marketId,
            Title = req.Title.Trim(),
            Slug = slug,
            Description = (req.Description ?? "").Trim(),
            PriceIqd = (req.PriceIqd > 0 ? req.PriceIqd : req.PriceUsd),
            DiscountPercent = ClampDiscount(req.DiscountPercent),
            PriceUsd = req.PriceUsd,
            IsPublished = req.IsPublished,
            IsFeatured = req.IsFeatured,
            Brand = brandSlug,
            Category = regularSelection.CategoryKey,
            SubCategory = regularSelection.SubCategoryKey,
            ProblemCategory = problemSelection.CategoryKey,
            ProblemSubCategory = problemSelection.SubCategoryKey,
            StockQuantity = Math.Max(0, req.StockQuantity),
            LowStockThreshold = Math.Max(0, req.LowStockThreshold),
            IsCouponAllowed = req.IsCouponAllowed,
            CreatedAt = DateTime.UtcNow
        };

        _db.Products.Add(p);
        await _db.SaveChangesAsync();
        await AdminActivityWriter.LogAsync(_db, User, "create", "product", p.Id.ToString(), $"رفع منتج: {p.Title}", $"البراند: {p.Brand}، التصنيف: {p.Category}، الدقيق: {p.SubCategory}، مشكلة: {p.ProblemCategory}، دقيق المشكلة: {p.ProblemSubCategory}", new { p.Title, p.Brand, p.Category, p.SubCategory, p.ProblemCategory, p.ProblemSubCategory }, HttpContext.RequestAborted);

        return CreatedAtAction(nameof(GetById), new { id = p.Id }, new { p.Id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update([FromRoute] Guid id, [FromBody] UpsertProductRequest req)
    {
        if (!ModelState.IsValid) return BadRequest(ModelState);

        var p = await _scope.Products().FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound(new { message = "Product not found" });

        var slug = NormalizeSlug(req.Slug);
        if (string.IsNullOrWhiteSpace(slug))
            slug = Slugify(req.Title);

        var exists = await _db.Products.AnyAsync(x => x.Id != id && x.Slug.ToLower() == slug);
        if (exists) return BadRequest(new { message = "Slug already exists" });

        var brandSlug = NormalizeSlug(req.Brand);
        if (string.IsNullOrWhiteSpace(brandSlug))
            return BadRequest(new { message = "Brand is required" });

        var brandOk = await _db.Brands.AsNoTracking().AnyAsync(b => b.IsActive && b.MarketId == p.MarketId && b.Slug.ToLower() == brandSlug);
        if (!brandOk)
            return BadRequest(new { message = "Invalid brand" });

        p.Title = req.Title.Trim();
        p.Slug = slug;
        p.Description = (req.Description ?? "").Trim();
        p.PriceIqd = (req.PriceIqd > 0 ? req.PriceIqd : req.PriceUsd);
        p.DiscountPercent = ClampDiscount(req.DiscountPercent);
        p.PriceUsd = req.PriceUsd;
        p.IsPublished = req.IsPublished;
        p.IsFeatured = req.IsFeatured;
        var regularSelection = await ValidateCategorySelectionAsync(p.MarketId, "regular", req.Category, req.SubCategory, required: true);
        if (!regularSelection.Ok) return BadRequest(new { message = regularSelection.Message });

        var problemSelection = await ValidateCategorySelectionAsync(p.MarketId, "problem", req.ProblemCategory, req.ProblemSubCategory, required: false);
        if (!problemSelection.Ok) return BadRequest(new { message = problemSelection.Message });

        if (!await _scope.CanUseCategoryAsync(p.MarketId, regularSelection.CategoryKey))
            return StatusCode(403, new { message = AdminScope.Denied });

        p.Brand = brandSlug;
        p.Category = regularSelection.CategoryKey;
        p.SubCategory = regularSelection.SubCategoryKey;
        p.ProblemCategory = problemSelection.CategoryKey;
        p.ProblemSubCategory = problemSelection.SubCategoryKey;
        p.StockQuantity = Math.Max(0, req.StockQuantity);
        p.LowStockThreshold = Math.Max(0, req.LowStockThreshold);
        p.IsCouponAllowed = req.IsCouponAllowed;

        await _db.SaveChangesAsync();
        await AdminActivityWriter.LogAsync(_db, User, "update", "product", p.Id.ToString(), $"تعديل منتج: {p.Title}", $"البراند: {p.Brand}، التصنيف: {p.Category}، الدقيق: {p.SubCategory}، مشكلة: {p.ProblemCategory}، دقيق المشكلة: {p.ProblemSubCategory}", new { p.Title, p.Brand, p.Category, p.SubCategory, p.ProblemCategory, p.ProblemSubCategory }, HttpContext.RequestAborted);
        return Ok(new { message = "Updated" });
    }

    [HttpPatch("{id:guid}/featured")]
    public async Task<IActionResult> SetFeatured([FromRoute] Guid id, [FromBody] SetFeaturedRequest req)
    {
        var p = await _scope.Products().FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound(new { message = "Product not found" });

        p.IsFeatured = req.IsFeatured;
        await _db.SaveChangesAsync();
        await AdminActivityWriter.LogAsync(_db, User, "feature", "product", p.Id.ToString(), $"تغيير تمييز المنتج: {p.Title}", req.IsFeatured ? "تم تمييز المنتج" : "تم إلغاء تمييز المنتج", new { p.Title, req.IsFeatured }, HttpContext.RequestAborted);
        return Ok(new { message = "Updated", id = p.Id, p.IsFeatured });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete([FromRoute] Guid id)
    {
        var product = await _scope.Products()
            .Include(p => p.Images)
            .FirstOrDefaultAsync(p => p.Id == id);

        if (product == null)
            return NotFound(new { message = "Product not found" });

        var hasOrders = await _db.OrderItems.AnyAsync(o => o.ProductId == id);
        if (hasOrders)
        {
            return BadRequest(new
            {
                message = "Cannot delete product because it has related orders. Unpublish it instead."
            });
        }

        if (product.Images?.Any() == true)
            _db.ProductImages.RemoveRange(product.Images);

        _db.Products.Remove(product);
        await _db.SaveChangesAsync();
        await AdminActivityWriter.LogAsync(_db, User, "delete", "product", id.ToString(), $"حذف منتج: {product.Title}", $"البراند: {product.Brand}، التصنيف: {product.Category}", new { product.Title, product.Brand, product.Category, product.SubCategory }, HttpContext.RequestAborted);

        return Ok(new { message = "Deleted successfully" });
    }

    // ============================
    // Images (Admin)
    // ============================

    [HttpGet("{id:guid}/images")]
    public async Task<IActionResult> GetImages([FromRoute] Guid id)
    {
        var exists = await _scope.Products().AnyAsync(x => x.Id == id);
        if (!exists) return NotFound(new { message = "Product not found" });

        var items = await _db.ProductImages
            .AsNoTracking()
            .Where(i => i.ProductId == id)
            .OrderBy(i => i.SortOrder)
            .ThenBy(i => i.CreatedAt)
            .Select(i => new { i.Id, i.Url, i.Alt, i.SortOrder })
            .ToListAsync();

        return Ok(new { items });
    }

    [HttpPost("{id:guid}/images")]
    [RequestSizeLimit(500_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 500_000_000)]
    public async Task<IActionResult> UploadImages([FromRoute] Guid id, [FromForm] List<IFormFile>? files, [FromForm] string? alt = null)
    {
        // يقبل صور كبيرة بدون رسالة "image too large".
        // يتم تحويل كل صورة تلقائياً إلى WebP مضغوط ومناسب للويب قبل الحفظ.
        files ??= new List<IFormFile>();
        if (files.Count == 0 && Request.HasFormContentType)
        {
            foreach (var f in Request.Form.Files)
                files.Add(f);
        }

        if (files.Count == 0)
            return BadRequest(new { message = "No files uploaded" });

        var product = await _scope.Products().FirstOrDefaultAsync(p => p.Id == id);
        if (product is null) return NotFound(new { message = "Product not found" });

        var currentMaxSort = await _db.ProductImages
            .Where(x => x.ProductId == id)
            .Select(x => (int?)x.SortOrder)
            .MaxAsync();

        var sort = currentMaxSort ?? 0;
        var allowedExt = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            ".jpg", ".jpeg", ".png", ".webp", ".bmp", ".gif"
        };
        var created = new List<object>();

        foreach (var file in files)
        {
            if (file is null || file.Length <= 0) continue;

            var ext = Path.GetExtension(file.FileName);
            if (string.IsNullOrWhiteSpace(ext) || !allowedExt.Contains(ext))
                return BadRequest(new { message = "Invalid file type. Allowed: jpg, jpeg, png, webp, bmp, gif" });

            var safeAlt = string.IsNullOrWhiteSpace(alt)
                ? $"{product.Title} - DR SEOUL BEAUTY Iraq"
                : alt.Trim();

            var optimized = await ImageOptimizer.OptimizeImageToWebpAsync(file, HttpContext.RequestAborted);
            await using var optimizedStream = optimized.Stream;
            var key = $"products/{id}/{Guid.NewGuid():N}{optimized.Extension}";
            var upload = await _storage.UploadAsync(optimizedStream, key, optimized.ContentType, HttpContext.RequestAborted);

            sort += 1;
            var img = new ProductImage
            {
                Id = Guid.NewGuid(),
                ProductId = id,
                Url = upload.Url,
                Alt = safeAlt,
                SortOrder = sort,
                CreatedAt = DateTime.UtcNow
            };

            _db.ProductImages.Add(img);
            created.Add(new { img.Id, img.Url, img.Alt, img.SortOrder, format = upload.Url.EndsWith(".webp", StringComparison.OrdinalIgnoreCase) ? "webp" : "original" });
        }

        await _db.SaveChangesAsync();
        await AdminActivityWriter.LogAsync(_db, User, "upload_images", "product", id.ToString(), $"رفع صور للمنتج: {product.Title}", $"عدد الصور: {created.Count}", new { product.Title, Count = created.Count }, HttpContext.RequestAborted);
        return Ok(new
        {
            items = created,
            urls = created.Select(x => x.GetType().GetProperty("Url")?.GetValue(x)?.ToString()).Where(x => !string.IsNullOrWhiteSpace(x)).ToArray(),
            message = "Images uploaded and optimized successfully."
        });
    }

    [HttpDelete("{id:guid}/images/{imageId:guid}")]
    public async Task<IActionResult> DeleteImage([FromRoute] Guid id, [FromRoute] Guid imageId)
    {
        if (!await _scope.Products().AnyAsync(p => p.Id == id)) return NotFound(new { message = "Product not found" });
        var img = await _db.ProductImages.FirstOrDefaultAsync(x => x.ProductId == id && x.Id == imageId);
        if (img is null) return NotFound(new { message = "Image not found" });

        var key = ExtractStorageKeyFromUrl(img.Url);
        if (!string.IsNullOrWhiteSpace(key))
            await _storage.DeleteAsync(key, HttpContext.RequestAborted);

        _db.ProductImages.Remove(img);
        await _db.SaveChangesAsync();

        return NoContent();
    }

    // ============================
    // Helpers
    // ============================

    private static string NormalizeSlug(string? input)
    {
        if (string.IsNullOrWhiteSpace(input)) return "";
        return Slugify(input);
    }

    private static string Slugify(string s)
    {
        s = (s ?? string.Empty).Trim().ToLowerInvariant();
        s = Regex.Replace(s, "[`'\"]+", string.Empty);
        s = Regex.Replace(s, @"[^a-z0-9\u0600-\u06FF]+", "-");
        s = Regex.Replace(s, @"-+", "-");
        return s.Trim('-');
    }

    private static int ClampDiscount(int value)
    {
        if (value < 0) return 0;
        if (value > 100) return 100;
        return value;
    }


    private async Task<CategorySelectionResult> ValidateCategorySelectionAsync(Guid marketId, string section, string? categoryRaw, string? subCategoryRaw, bool required)
    {
        if (!required && string.IsNullOrWhiteSpace(categoryRaw))
        {
            return CategorySelectionResult.Success("", "");
        }

        var categoryKey = NormalizeCategory(categoryRaw);
        var subCategoryKey = NormalizeSubCategory(subCategoryRaw);

        if (string.IsNullOrWhiteSpace(categoryKey) || categoryKey == "general" && required && string.IsNullOrWhiteSpace(categoryRaw))
        {
            return required
                ? CategorySelectionResult.Fail(section == "problem" ? "Problem category is required" : "Category is required")
                : CategorySelectionResult.Success("", "");
        }

        var parent = await _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.IsActive &&
                c.MarketId == marketId &&
                c.Section.ToLower() == section.ToLower() &&
                c.ParentId == null &&
                c.Key.ToLower() == categoryKey);

        if (parent is null)
        {
            return CategorySelectionResult.Fail(section == "problem" ? "Invalid problem category" : "Invalid category");
        }

        if (!parent.HasDetailSections)
        {
            return CategorySelectionResult.Success(parent.Key, "");
        }

        // التفاصيل الدقيقة اختيارية: إذا اختار الأدمن التصنيف الرئيسي فقط نحفظ المنتج تحت التصنيف الرئيسي،
        // وإذا اختار تصنيفًا دقيقًا نتحقق منه ونحفظه حتى تظهر الصفحات الدقيقة بدقة.
        if (string.IsNullOrWhiteSpace(subCategoryKey))
        {
            return CategorySelectionResult.Success(parent.Key, "");
        }

        var child = await _db.Categories
            .AsNoTracking()
            .FirstOrDefaultAsync(c =>
                c.IsActive &&
                c.MarketId == marketId &&
                c.Section.ToLower() == section.ToLower() &&
                c.ParentId == parent.Id &&
                c.Key.ToLower() == subCategoryKey);

        if (child is null)
        {
            return CategorySelectionResult.Fail(section == "problem"
                ? "Invalid problem detail category for selected problem category"
                : "Invalid sub category for selected category");
        }

        return CategorySelectionResult.Success(parent.Key, child.Key);
    }

    private sealed record CategorySelectionResult(bool Ok, string CategoryKey, string SubCategoryKey, string Message)
    {
        public static CategorySelectionResult Success(string categoryKey, string subCategoryKey) => new(true, categoryKey, subCategoryKey, "");
        public static CategorySelectionResult Fail(string message) => new(false, "", "", message);
    }

    private static string NormalizeCategory(string? value)
    {
        var v = (value ?? string.Empty).Trim().ToLowerInvariant();
        return string.IsNullOrWhiteSpace(v) ? "general" : v;
    }

    private static string NormalizeSubCategory(string? value)
    {
        return (value ?? string.Empty).Trim().ToLowerInvariant();
    }

    private static string ExtractStorageKeyFromUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return "";
        try
        {
            var u = new Uri(url);
            return u.AbsolutePath.TrimStart('/');
        }
        catch
        {
            return url.TrimStart('/');
        }
    }
}

public class UpsertProductRequest
{
    [Required]
    [MinLength(2)]
    public string Title { get; set; } = "";

    public string? Slug { get; set; }
    public string? Description { get; set; }

    [Range(0, 999999999)]
    public decimal PriceIqd { get; set; }

    [Range(0, 100)]
    public int DiscountPercent { get; set; } = 0;

    [Range(0, 999999)]
    public decimal PriceUsd { get; set; }

    [Required]
    [MinLength(1)]
    public string Brand { get; set; } = "Unspecified";

    public bool IsPublished { get; set; }
    public bool IsFeatured { get; set; }
    public string? Category { get; set; }
    public string? SubCategory { get; set; }
    public string? ProblemCategory { get; set; }
    public string? ProblemSubCategory { get; set; }
    [Range(0, 999999)]
    public int StockQuantity { get; set; } = 100;
    [Range(0, 999999)]
    public int LowStockThreshold { get; set; } = 5;
    public bool IsCouponAllowed { get; set; } = true;
}

public class SetFeaturedRequest
{
    public bool IsFeatured { get; set; }
}
