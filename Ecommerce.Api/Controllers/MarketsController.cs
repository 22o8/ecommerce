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
            .Select(m => new { m.Id, m.Code, m.NameAr, m.NameEn, m.FlagUrl, m.IsActive })
            .ToListAsync(ct));
}
