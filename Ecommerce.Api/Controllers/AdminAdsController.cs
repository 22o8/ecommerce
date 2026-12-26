using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure.Data;
using Ecommerce.Api.Infrastructure.Storage;
using Ecommerce.Api.Infrastructure.Images;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/admin/ads")]
[Authorize(Roles = "Admin")]
public class AdminAdsController : ControllerBase
{
    private readonly AppDbContext _db;
    private readonly IObjectStorage _storage;

    public AdminAdsController(AppDbContext db, IObjectStorage storage)
    {
        _db = db;
        _storage = storage;
    }

    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? placement = null, [FromQuery] AdType? type = null, [FromQuery] string? market = null)
    {
        var q = _db.Ads.AsNoTracking().AsQueryable();
        if (await _db.ResolveMarketAsync(market, User) is Guid marketId) q = q.Where(x => x.MarketId == null || x.MarketId == marketId);
        if (!string.IsNullOrWhiteSpace(placement)) q = q.Where(x => x.Placement == placement);
        if (type.HasValue) q = q.Where(x => x.Type == type.Value);

        var items = await q
            .OrderBy(x => x.Type)
            .ThenBy(x => x.Placement)
            .ThenBy(x => x.SortOrder)
            .ThenByDescending(x => x.UpdatedAt)
            .ToListAsync();
        var codes = await CodesAsync();

        return Ok(items.Select(x => ToDto(x, codes)));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Get(Guid id)
    {
        var x = await _db.Ads.AsNoTracking().FirstOrDefaultAsync(a => a.Id == id);
        if (x is null) return NotFound();

        return Ok(ToDto(x, await CodesAsync()));
    }

    public record SaveAdRequest(
        string Type,
        string Placement,
        string Title,
        string? Subtitle,
        string ImageUrl,
        List<string>? ImageUrls,
        string? LinkUrl,
        Guid? ProductId,
        int SortOrder,
        bool IsEnabled,
        DateTimeOffset? StartAt,
        DateTimeOffset? EndAt,
        bool? IsNewUserOnly,
        string? WelcomeCouponCode,
        int? WelcomePoints,
        // رمز المتجر أو "all". بدونه: الإعلان الجديد للمتجر الأساسي، والتعديل ما يغير المتجر.
        string? Market = null
    );

    private Task<Dictionary<Guid, string>> CodesAsync() => _db.Markets.AsNoTracking().ToDictionaryAsync(m => m.Id, m => m.Code);

    private static bool IsWelcome(SaveAdRequest req)
        => req.IsNewUserOnly == true || string.Equals(req.Placement?.Trim(), "welcome_new_user", StringComparison.OrdinalIgnoreCase);

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveAdRequest req)
    {
        var type = ParseType(req.Type);
        if (type == AdType.Product && req.ProductId is null)
            return BadRequest(new { message = "Product ad requires ProductId" });
        if (type == AdType.Product && req.ProductId is not null)
        {
            var exists = await _db.Products.AsNoTracking().AnyAsync(p => p.Id == req.ProductId.Value);
            if (!exists) return BadRequest(new { message = "Selected product was not found" });
        }
        var store = req.Market is null ? (Ok: true, Id: (Guid?)Market.DefaultId) : await _db.ParseStoreAsync(req.Market);
        if (!store.Ok) return BadRequest(new { message = MarketQueries.UnknownStore });
        var ad = new Ad
        {
            Type = type,
            MarketId = IsWelcome(req) ? null : store.Id,
            Placement = string.IsNullOrWhiteSpace(req.Placement) ? "home_top" : req.Placement.Trim(),
            Title = req.Title ?? string.Empty,
            Subtitle = req.Subtitle,
            ImageUrl = ResolvePrimaryImage(req.ImageUrl, req.ImageUrls),
            ImageUrlsJson = SerializeImageUrls(req.ImageUrl, req.ImageUrls),
            LinkUrl = req.LinkUrl,
            IsNewUserOnly = req.IsNewUserOnly == true || string.Equals(req.Placement?.Trim(), "welcome_new_user", StringComparison.OrdinalIgnoreCase),
            WelcomeCouponCode = string.IsNullOrWhiteSpace(req.WelcomeCouponCode) ? null : req.WelcomeCouponCode.Trim().ToUpperInvariant(),
            WelcomePoints = Math.Max(0, req.WelcomePoints ?? 0),
            ProductId = req.ProductId,
            SortOrder = req.SortOrder,
            IsEnabled = req.IsEnabled,
            StartAt = req.StartAt,
            EndAt = req.EndAt,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _db.Ads.Add(ad);
        await _db.SaveChangesAsync();
        return Ok(ToDto(ad, await CodesAsync()));
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveAdRequest req)
    {
        var ad = await _db.Ads.FirstOrDefaultAsync(x => x.Id == id);
        if (ad is null) return NotFound();

        var type = ParseType(req.Type);
        if (type == AdType.Product && req.ProductId is null)
            return BadRequest(new { message = "Product ad requires ProductId" });
        if (type == AdType.Product && req.ProductId is not null)
        {
            var exists = await _db.Products.AsNoTracking().AnyAsync(p => p.Id == req.ProductId.Value);
            if (!exists) return BadRequest(new { message = "Selected product was not found" });
        }

        if (req.Market is not null)
        {
            var store = await _db.ParseStoreAsync(req.Market);
            if (!store.Ok) return BadRequest(new { message = MarketQueries.UnknownStore });
            ad.MarketId = store.Id;
        }
        if (IsWelcome(req)) ad.MarketId = null;

        ad.Type = type;
        ad.Placement = string.IsNullOrWhiteSpace(req.Placement) ? ad.Placement : req.Placement.Trim();
        ad.Title = req.Title ?? string.Empty;
        ad.Subtitle = req.Subtitle;
        ad.ImageUrl = ResolvePrimaryImage(req.ImageUrl, req.ImageUrls);
        ad.ImageUrlsJson = SerializeImageUrls(req.ImageUrl, req.ImageUrls);
        ad.LinkUrl = req.LinkUrl;
        ad.IsNewUserOnly = req.IsNewUserOnly == true || string.Equals(req.Placement?.Trim(), "welcome_new_user", StringComparison.OrdinalIgnoreCase);
        ad.WelcomeCouponCode = string.IsNullOrWhiteSpace(req.WelcomeCouponCode) ? null : req.WelcomeCouponCode.Trim().ToUpperInvariant();
        ad.WelcomePoints = Math.Max(0, req.WelcomePoints ?? 0);
        ad.ProductId = req.ProductId;
        ad.SortOrder = req.SortOrder;
        ad.IsEnabled = req.IsEnabled;
        ad.StartAt = req.StartAt;
        ad.EndAt = req.EndAt;
        ad.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync();
        return Ok(ToDto(ad, await CodesAsync()));
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id)
    {
        var ad = await _db.Ads.FirstOrDefaultAsync(x => x.Id == id);
        if (ad is null) return NotFound();
        _db.Ads.Remove(ad);
        await _db.SaveChangesAsync();
        return Ok();
    }

    [HttpPost("upload")]
    [RequestSizeLimit(500_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = 500_000_000)]
    public async Task<ActionResult<object>> Upload([FromForm] IFormFile? file)
    {
        if ((file is null || file.Length == 0) && Request.HasFormContentType && Request.Form.Files.Count > 0)
            file = Request.Form.Files[0];

        if (file is null || file.Length == 0)
            return BadRequest(new { message = "File is required" });

        var id = Guid.NewGuid();
        var optimized = await ImageOptimizer.OptimizeImageToWebpAsync(file, HttpContext.RequestAborted);
        await using var stream = optimized.Stream;
        var key = $"uploads/ads/{id}{optimized.Extension}";
        var stored = await _storage.UploadAsync(stream, key, optimized.ContentType, HttpContext.RequestAborted);

        return Ok(new { url = stored.Url, key = stored.Key, optimized = optimized.Optimized });
    }


    private static object ToDto(Ad x, Dictionary<Guid, string> codes)
    {
        return new
        {
            x.Id,
            type = x.Type.ToString().ToLowerInvariant(),
            market = x.MarketId is Guid mid ? codes.GetValueOrDefault(mid) : "all",
            x.Placement,
            x.Title,
            x.Subtitle,
            x.ImageUrl,
            imageUrls = ParseImageUrls(x.ImageUrlsJson, x.ImageUrl),
            x.LinkUrl,
            x.IsNewUserOnly,
            x.WelcomeCouponCode,
            x.WelcomePoints,
            x.ProductId,
            x.SortOrder,
            x.IsEnabled,
            x.StartAt,
            x.EndAt,
            x.CreatedAt,
            x.UpdatedAt
        };
    }

    private static AdType ParseType(string? t)
    {
        var s = (t ?? "").Trim().ToLowerInvariant();
        return s switch
        {
            "popup" => AdType.Popup,
            "banner" => AdType.Banner,
            "product" or "productads" or "product_ad" => AdType.Product,
            "slider" or "carousel" => AdType.Slider,
            _ => AdType.Banner
        };
    }

    [HttpDelete]
    public async Task<IActionResult> DeleteAll([FromQuery] string? placement = null, [FromQuery] string? type = null, [FromQuery] string? market = null)
    {
        var q = _db.Ads.AsQueryable();
        // "حذف الكل" من داخل متجر يحذف إعلانات هذا المتجر فقط، ولا يمس المشتركة ولا باقي المتاجر.
        if (!string.IsNullOrWhiteSpace(market))
        {
            var store = await _db.ParseStoreAsync(market);
            if (!store.Ok) return BadRequest(new { message = MarketQueries.UnknownStore });
            q = q.Where(x => x.MarketId == store.Id);
        }
        if (!string.IsNullOrWhiteSpace(placement)) q = q.Where(x => x.Placement == placement.Trim());
        if (!string.IsNullOrWhiteSpace(type)) q = q.Where(x => x.Type == ParseType(type));

        var items = await q.ToListAsync();
        if (items.Count == 0) return Ok(new { deleted = 0 });

        _db.Ads.RemoveRange(items);
        await _db.SaveChangesAsync();
        return Ok(new { deleted = items.Count });
    }

    private static string ResolvePrimaryImage(string? imageUrl, List<string>? imageUrls)
    {
        var list = (imageUrls ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToList();
        if (list.Count > 0) return list[0];
        return imageUrl?.Trim() ?? string.Empty;
    }

    private static string? SerializeImageUrls(string? imageUrl, List<string>? imageUrls)
    {
        var list = (imageUrls ?? new List<string>()).Where(x => !string.IsNullOrWhiteSpace(x)).Select(x => x.Trim()).Distinct().ToList();
        if (list.Count == 0 && !string.IsNullOrWhiteSpace(imageUrl)) list.Add(imageUrl.Trim());
        return list.Count == 0 ? null : JsonSerializer.Serialize(list);
    }

    private static List<string> ParseImageUrls(string? json, string? fallbackImage)
    {
        try
        {
            var arr = string.IsNullOrWhiteSpace(json)
                ? new List<string>()
                : (JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>());
            if (arr.Count == 0 && !string.IsNullOrWhiteSpace(fallbackImage)) arr.Add(fallbackImage);
            return arr.Where(x => !string.IsNullOrWhiteSpace(x)).ToList();
        }
        catch
        {
            return string.IsNullOrWhiteSpace(fallbackImage) ? new List<string>() : new List<string> { fallbackImage! };
        }
    }
}
