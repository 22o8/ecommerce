using System.Security.Claims;
using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Infrastructure.Auth;

/// <summary>
/// حدود صلاحية المستخدم الحالي داخل لوحة الإدارة. الأدمن يرى كل شيء،
/// والشريك يرى فقط الدول والأقسام المخصصة له. تُقرأ من قاعدة البيانات مع كل طلب
/// حتى يسري الإيقاف أو التعديل فوراً.
/// </summary>
public sealed class AdminScope(AppDbContext db, IHttpContextAccessor http)
{
    public const string Roles = "Admin,Partner";
    public const string Denied = "ما عندك صلاحية على هذه الدولة أو هذا القسم.";

    private ClaimsPrincipal User => http.HttpContext?.User ?? new ClaimsPrincipal();
    public bool IsAdmin => User.IsInRole("Admin");

    private IQueryable<PartnerScope> Mine
    {
        get
        {
            var userId = Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : Guid.Empty;
            return db.PartnerScopes.Where(s => s.Partner!.IsActive && s.Partner.UserId == userId);
        }
    }

    public IQueryable<Market> Markets()
    {
        var q = db.Markets.AsNoTracking();
        if (IsAdmin) return q;
        var mine = Mine;
        return q.Where(m => mine.Any(s => s.MarketId == m.Id));
    }

    public IQueryable<Product> Products()
    {
        if (IsAdmin) return db.Products;
        var mine = Mine;
        return db.Products.Where(p => mine.Any(s => s.MarketId == p.MarketId
            && (s.CategoryId == null || db.Categories.Any(c => c.Id == s.CategoryId && c.Key.ToLower() == p.Category.ToLower()))));
    }

    public IQueryable<Brand> Brands()
    {
        if (IsAdmin) return db.Brands;
        var mine = Mine;
        return db.Brands.Where(b => mine.Any(s => s.MarketId == b.MarketId));
    }

    public IQueryable<CategoryDefinition> Categories()
    {
        if (IsAdmin) return db.Categories;
        var mine = Mine;
        return db.Categories.Where(c => mine.Any(s => s.MarketId == c.MarketId
            && (s.CategoryId == null || s.CategoryId == c.Id || s.CategoryId == c.ParentId)));
    }

    /// <summary>إدارة الدولة كاملة: مطلوبة لتعديل البراندات والأقسام.</summary>
    public async Task<bool> HasFullMarketAsync(Guid marketId, CancellationToken ct = default)
        => IsAdmin || await Mine.AnyAsync(s => s.MarketId == marketId && s.CategoryId == null, ct);

    public async Task<bool> CanUseCategoryAsync(Guid marketId, string categoryKey, CancellationToken ct = default)
    {
        if (IsAdmin) return true;
        var key = categoryKey.ToLower();
        return await Mine.AnyAsync(s => s.MarketId == marketId
            && (s.CategoryId == null || db.Categories.Any(c => c.Id == s.CategoryId && c.Key.ToLower() == key)), ct);
    }

    /// <summary>سوق القوائم. بدون رمز = كل ما يخص المستخدم (null)، ورمز خارج صلاحيته = أول سوق له.</summary>
    public async Task<Guid?> MarketForListAsync(string? code, CancellationToken ct = default)
    {
        var c = (code ?? "").Trim().ToLowerInvariant();
        if (c.Length == 0) return null;
        return await Markets().Where(m => m.Code == c).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct)
            ?? await Markets().OrderBy(m => m.SortOrder).ThenBy(m => m.CreatedAt).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct)
            ?? Guid.Empty;
    }

    /// <summary>سوق الإضافة. الرمز الخاطئ يرجع null حتى لا ينحفظ شيء بدولة غير مقصودة.</summary>
    public async Task<Guid?> MarketForCreateAsync(string? code, CancellationToken ct = default)
    {
        var c = (code ?? "").Trim().ToLowerInvariant();
        var q = c.Length == 0 ? Markets().Where(m => m.Id == Market.DefaultId) : Markets().Where(m => m.Code == c);
        return await q.Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct);
    }
}
