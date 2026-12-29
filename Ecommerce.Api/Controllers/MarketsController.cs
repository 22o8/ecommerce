using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/markets")]
public class MarketsController(AppDbContext db) : ControllerBase
{
    // GET /api/markets — الدول الظاهرة للزبائن
    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await db.Markets.AsNoTracking()
            // الإدارة والشركاء يشوفون المخفية أيضاً حتى يعاينوها قبل الإطلاق
            .Where(m => m.IsActive || User.IsInRole("Admin") || User.IsInRole("Partner"))
            .OrderBy(m => m.SortOrder).ThenBy(m => m.CreatedAt)
            .Select(m => new
            {
                m.Id, m.Code, m.NameAr, m.NameEn, m.StoreName, m.FlagUrl, m.CoverUrl, m.IsActive,
                logoUrl = m.LogoUrl == "" && m.Id == Market.DefaultId
                    ? db.AppearanceConfigs.OrderByDescending(a => a.UpdatedAt).Select(a => a.SiteLogoUrl).FirstOrDefault() ?? ""
                    : m.LogoUrl,
                productCount = db.Products.Count(p => p.MarketId == m.Id && p.IsPublished)
            })
            .ToListAsync(ct));
}
