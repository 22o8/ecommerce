using System.Security.Claims;
using System.Text.Json;
using Anthropic.Exceptions;
using Ecommerce.Api.Infrastructure.Data;
using Ecommerce.Api.Infrastructure.SkinCheck;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/skin-check")]
public class SkinCheckController(AppDbContext db, SkinCheckService service, SkinCheckQuota quota, ILogger<SkinCheckController> log) : ControllerBase
{
    private const int MaxImageBytes = 2 * 1024 * 1024;

    public record CheckRequest(string? Image, string? Note, string? Market, string? Locale, bool Consent);

    /// <summary>التطبيق يخفي الميزة إذا مفتاح الذكاء الاصطناعي مو مضاف بالسيرفر.</summary>
    [HttpGet]
    public IActionResult Status() => Ok(new { enabled = service.Enabled });

    [HttpPost]
    [Authorize]
    [RequestSizeLimit(3 * 1024 * 1024)]
    public async Task<IActionResult> Check(CheckRequest req, CancellationToken ct)
    {
        if (!Guid.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId)) return Unauthorized();
        if (!service.Enabled) return StatusCode(503, new { message = "فحص البشرة غير متوفر حالياً." });
        if (!req.Consent) return BadRequest(new { message = "لازم توافق على إرسال الصورة قبل الفحص." });

        var image = new byte[MaxImageBytes];
        if (string.IsNullOrEmpty(req.Image) || !Convert.TryFromBase64String(req.Image, image, out var size)
            || size < 1000 || image[0] != 0xFF || image[1] != 0xD8 || image[2] != 0xFF)
            return BadRequest(new { message = "الصورة غير صالحة. صوّر من جديد." });

        var marketId = await db.ResolveMarketAsync(string.IsNullOrWhiteSpace(req.Market) ? "default" : req.Market, User, ct);
        var items = await db.Products.AsNoTracking().OnSale(db, marketId).Where(p => p.StockQuantity > 0)
            .OrderByDescending(p => p.ProblemCategory != "").ThenByDescending(p => p.RatingCount).ThenBy(p => p.Id).Take(300)
            .Select(p => new SkinCheckItem(p.Id, p.Title, p.Description, p.ProblemCategory)).ToListAsync(ct);
        if (items.Count == 0) return BadRequest(new { message = "ماكو منتجات متوفرة بهذا المتجر حالياً." });

        var (ok, storeFull, refund) = quota.Take(userId);
        if (!ok)
            return StatusCode(429, new { message = storeFull ? "وصلت فحوصات اليوم للحد الأقصى. جرّب باچر أو راسلنا واتساب." : "استخدمت كل فحوصاتك لليوم. جرّب باچر أو راسلنا واتساب." });

        try
        {
            var r = await service.RunAsync(image[..size], req.Note, req.Locale == "en", items, ct);
            if (r is not null)
                return Ok(new { status = r.Status, title = r.Title, explanation = r.Explanation, tips = r.Tips, picks = r.Picks.Select(p => new { productId = p.Id, why = p.Why, howToUse = p.HowToUse }) });
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // الزبون طلع من الشاشة. الفحص انحسب عليه لأن الصورة انرسلت.
            return new EmptyResult();
        }
        catch (Exception e) when (e is AnthropicException or HttpRequestException or JsonException or OperationCanceledException)
        {
            log.LogError("Skin check failed: {Type} {Status}", e.GetType().Name, (e as AnthropicApiException)?.StatusCode);
        }
        refund();
        return StatusCode(503, new { message = "تعذر فحص الصورة حالياً. جرّب مرة ثانية بعد شوية." });
    }
}
