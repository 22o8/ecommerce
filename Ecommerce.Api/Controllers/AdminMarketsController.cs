using System.ComponentModel.DataAnnotations;
using System.Text.RegularExpressions;
using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure.Auth;
using Ecommerce.Api.Infrastructure.Data;
using Ecommerce.Api.Infrastructure.Images;
using Ecommerce.Api.Infrastructure.Storage;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/admin/markets")]
[Authorize(Roles = "Admin")]
public class AdminMarketsController(AppDbContext db, IObjectStorage storage) : ControllerBase
{
    public class SaveMarketRequest
    {
        [MaxLength(20)] public string? Code { get; set; }
        [Required, MaxLength(80)] public string NameAr { get; set; } = "";
        [MaxLength(80)] public string? NameEn { get; set; }
        [MaxLength(80)] public string? StoreName { get; set; }
        [MaxLength(2000)] public string? FlagUrl { get; set; }
        [MaxLength(2000)] public string? LogoUrl { get; set; }
        [MaxLength(2000)] public string? CoverUrl { get; set; }
        public int SortOrder { get; set; }
        public bool IsActive { get; set; } = true;
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await db.Markets.AsNoTracking().OrderBy(m => m.SortOrder).ThenBy(m => m.CreatedAt)
            .Select(m => new
            {
                m.Id, m.Code, m.NameAr, m.NameEn, m.StoreName, m.FlagUrl, m.LogoUrl, m.CoverUrl, m.SortOrder, m.IsActive,
                products = db.Products.Count(p => p.MarketId == m.Id),
                brands = db.Brands.Count(b => b.MarketId == m.Id),
                categories = db.Categories.Count(c => c.MarketId == m.Id),
                ads = db.Ads.Count(a => a.MarketId == m.Id),
                partners = db.PartnerScopes.Where(s => s.MarketId == m.Id).Select(s => s.PartnerId).Distinct().Count()
            }).ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SaveMarketRequest req, CancellationToken ct)
    {
        var code = (req.Code ?? "").Trim().ToLowerInvariant();
        // كلمتان محجوزتان: "default" يرسلها الموقع قبل اختيار الدولة، و "all" تعني كل المتاجر.
        if (!Regex.IsMatch(code, "^[a-z]{2,20}$") || code is "default" or "all")
            return BadRequest(new { message = "رمز الدولة لازم يكون حروف إنكليزية فقط، مثل tr أو usa." });
        if (string.IsNullOrWhiteSpace(req.NameAr)) return BadRequest(new { message = "اسم الدولة مطلوب." });
        if (await db.Markets.AnyAsync(m => m.Code == code, ct))
            return BadRequest(new { message = "رمز الدولة مستخدم مسبقاً." });

        var m = new Market { Code = code };
        Apply(m, req);
        db.Markets.Add(m);
        await db.SaveChangesAsync(ct);
        await AdminActivityWriter.LogAsync(db, User, "create", "market", m.Id.ToString(), $"إضافة دولة: {m.NameAr}", $"الرمز: {m.Code}", new { m.Code, m.NameAr }, ct);
        return Ok(new { m.Id, m.Code });
    }

    // الرمز لا يتغير بعد الإضافة لأنه محفوظ عند الزبائن.
    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SaveMarketRequest req, CancellationToken ct)
    {
        var m = await db.Markets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (m is null) return NotFound(new { message = "الدولة غير موجودة." });
        if (string.IsNullOrWhiteSpace(req.NameAr)) return BadRequest(new { message = "اسم الدولة مطلوب." });
        if (m.IsActive && !req.IsActive && !await db.Markets.AnyAsync(x => x.Id != id && x.IsActive, ct))
            return BadRequest(new { message = "لازم تبقى دولة واحدة ظاهرة على الأقل." });

        Apply(m, req);
        await db.SaveChangesAsync(ct);
        await AdminActivityWriter.LogAsync(db, User, "update", "market", m.Id.ToString(), $"تعديل دولة: {m.NameAr}", m.IsActive ? "ظاهرة" : "مخفية", new { m.Code, m.NameAr, m.IsActive }, ct);
        return Ok(new { m.Id });
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var m = await db.Markets.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (m is null) return NotFound(new { message = "الدولة غير موجودة." });
        if (id == Market.DefaultId) return BadRequest(new { message = "هذه الدولة الأساسية، تقدر تخفيها بس ما تنحذف." });
        if (await db.Products.AnyAsync(p => p.MarketId == id, ct) || await db.Brands.AnyAsync(b => b.MarketId == id, ct)
            || await db.Categories.AnyAsync(c => c.MarketId == id, ct) || await db.PartnerScopes.AnyAsync(s => s.MarketId == id, ct)
            || await db.Ads.AnyAsync(a => a.MarketId == id, ct) || await db.Coupons.AnyAsync(c => c.MarketId == id, ct))
            return BadRequest(new { message = "المتجر بيه منتجات أو براندات أو أقسام أو إعلانات أو كوبونات أو شركاء. اخفيه بدل الحذف." });
        if (m.IsActive && !await db.Markets.AnyAsync(x => x.Id != id && x.IsActive, ct))
            return BadRequest(new { message = "لازم تبقى دولة واحدة ظاهرة على الأقل." });

        db.Markets.Remove(m);
        await db.SaveChangesAsync(ct);
        await AdminActivityWriter.LogAsync(db, User, "delete", "market", id.ToString(), $"حذف دولة: {m.NameAr}", $"الرمز: {m.Code}", new { m.Code, m.NameAr }, ct);
        return Ok(new { ok = true });
    }

    [HttpPost("upload")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> UploadImage([FromForm] IFormFile? file, CancellationToken ct)
    {
        if (file is null || file.Length == 0) return BadRequest(new { message = "اختر صورة." });
        var optimized = await ImageOptimizer.OptimizeImageToWebpAsync(file, ct);
        await using var stream = optimized.Stream;
        var stored = await storage.UploadAsync(stream, $"uploads/markets/{Guid.NewGuid():N}{optimized.Extension}", optimized.ContentType, ct);
        return Ok(new { url = stored.Url });
    }

    private static void Apply(Market m, SaveMarketRequest req)
    {
        m.NameAr = req.NameAr.Trim();
        m.NameEn = (req.NameEn ?? "").Trim();
        m.StoreName = (req.StoreName ?? "").Trim();
        m.FlagUrl = (req.FlagUrl ?? "").Trim();
        m.LogoUrl = (req.LogoUrl ?? "").Trim();
        m.CoverUrl = (req.CoverUrl ?? "").Trim();
        m.SortOrder = req.SortOrder;
        m.IsActive = req.IsActive;
    }
}

/// <summary>الدول التي يحق للمستخدم الحالي إدارتها (الأدمن: كلها).</summary>
[ApiController]
[Route("api/admin/my-markets")]
[Authorize(Roles = AdminScope.Roles)]
public class AdminMyMarketsController(AdminScope scope) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
    {
        var markets = await scope.Markets().OrderBy(m => m.SortOrder).ThenBy(m => m.CreatedAt).ToListAsync(ct);
        var result = new List<object>();
        foreach (var m in markets)
        {
            var full = await scope.HasFullMarketAsync(m.Id, ct);
            // فارغة = كل الأقسام
            var categories = full
                ? new List<string>()
                : await scope.Categories().Where(c => c.MarketId == m.Id && c.ParentId == null && c.Section == "regular").Select(c => c.Key).ToListAsync(ct);
            result.Add(new { m.Id, m.Code, m.NameAr, m.NameEn, m.StoreName, m.FlagUrl, m.IsActive, full, categories });
        }
        return Ok(result);
    }
}
