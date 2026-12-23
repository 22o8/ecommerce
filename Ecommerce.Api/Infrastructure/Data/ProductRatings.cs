using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Infrastructure.Data;

public static class ProductRatings
{
    /// <summary>يعيد حساب معدل وعدد تقييمات المنتج. الحفظ على المستدعي.</summary>
    public static async Task RefreshAsync(AppDbContext db, Guid productId, CancellationToken ct = default)
    {
        var stats = await db.ProductReviews
            .Where(x => x.ProductId == productId && x.Status == "Approved")
            .GroupBy(x => x.ProductId)
            .Select(g => new { Count = g.Count(), Avg = g.Average(x => (decimal)x.Rating) })
            .FirstOrDefaultAsync(ct);

        var product = await db.Products.FirstOrDefaultAsync(x => x.Id == productId, ct);
        if (product is null) return;

        product.RatingCount = stats?.Count ?? 0;
        product.RatingAvg = stats == null ? 0m : Math.Round(stats.Avg, 2);
    }
}
