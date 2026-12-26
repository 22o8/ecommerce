using System.Security.Claims;
using Ecommerce.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Infrastructure.Data;

public static class MarketQueries
{
    /// <summary>
    /// يحول رمز السوق القادم من الموقع أو التطبيق إلى معرّف.
    /// بدون رمز = كل الأسواق الظاهرة (null). رمز غير معروف أو سوق مخفي = أول سوق ظاهر.
    /// الإدارة والشركاء يقدرون يعاينون السوق المخفي قبل إطلاقه.
    /// </summary>
    public static async Task<Guid?> ResolveMarketAsync(this AppDbContext db, string? code, ClaimsPrincipal user, CancellationToken ct = default)
    {
        var c = (code ?? "").Trim().ToLowerInvariant();
        if (c.Length == 0) return null;

        var staff = user.IsInRole("Admin") || user.IsInRole("Partner");
        var ids = db.Markets.AsNoTracking();
        return await ids.Where(m => m.Code == c && (m.IsActive || staff)).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct)
            ?? await ids.Where(m => m.IsActive).OrderBy(m => m.SortOrder).ThenBy(m => m.CreatedAt).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct)
            ?? Guid.Empty;
    }

    /// <summary>
    /// متجر الإعلان أو الكوبون عند الحفظ: "all" = كل المتاجر (null)، وإلا رمز متجر موجود.
    /// Ok = false إذا الرمز غير معروف، حتى لا ينحفظ شيء بمتجر غير مقصود.
    /// </summary>
    public static async Task<(bool Ok, Guid? Id)> ParseStoreAsync(this AppDbContext db, string market, CancellationToken ct = default)
    {
        var c = market.Trim().ToLowerInvariant();
        if (c == "all") return (true, null);
        var id = await db.Markets.AsNoTracking().Where(m => m.Code == c).Select(m => (Guid?)m.Id).FirstOrDefaultAsync(ct);
        return (id != null, id);
    }

    public const string UnknownStore = "المتجر المختار غير موجود.";

    /// <summary>المنتجات المنشورة داخل سوق معيّن، أو داخل كل الأسواق الظاهرة.</summary>
    public static IQueryable<Product> OnSale(this IQueryable<Product> q, AppDbContext db, Guid? marketId = null)
        => marketId is Guid id
            ? q.Where(p => p.IsPublished && p.MarketId == id)
            : q.Where(p => p.IsPublished && db.Markets.Any(m => m.Id == p.MarketId && m.IsActive));
}
