using System.ComponentModel.DataAnnotations;
using Ecommerce.Api.Domain.Entities;
using Ecommerce.Api.Infrastructure.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Controllers;

[ApiController]
[Route("api/admin/partners")]
[Authorize(Roles = "Admin")]
public class AdminPartnersController(AppDbContext db) : ControllerBase
{
    public record ScopeRequest(Guid MarketId, Guid? CategoryId);

    public class SavePartnerRequest
    {
        [Required, MaxLength(160)] public string Name { get; set; } = "";
        [MaxLength(1000)] public string? Note { get; set; }
        public bool IsActive { get; set; } = true;
        [MaxLength(200)] public string? Email { get; set; }
        [MaxLength(40)] public string? Phone { get; set; }
        /// <summary>مطلوبة عند الإضافة، واختيارية عند التعديل.</summary>
        public string? Password { get; set; }
        public List<ScopeRequest> Scopes { get; set; } = new();
    }

    [HttpGet]
    public async Task<IActionResult> List(CancellationToken ct)
        => Ok(await db.Partners.AsNoTracking().OrderByDescending(p => p.CreatedAt)
            .Select(p => new
            {
                p.Id, p.Name, p.Note, p.IsActive, p.CreatedAt,
                email = p.User!.Email,
                phone = p.User.Phone,
                scopes = p.Scopes.Select(s => new
                {
                    s.MarketId,
                    s.CategoryId,
                    marketName = db.Markets.Where(m => m.Id == s.MarketId).Select(m => m.NameAr).FirstOrDefault(),
                    categoryName = db.Categories.Where(c => c.Id == s.CategoryId).Select(c => c.NameAr).FirstOrDefault()
                }).ToList()
            }).ToListAsync(ct));

    [HttpPost]
    public async Task<IActionResult> Create([FromBody] SavePartnerRequest req, CancellationToken ct)
    {
        var (scopes, error) = await ReadScopesAsync(req, ct);
        if (error != null) return BadRequest(new { message = error });

        var email = (req.Email ?? "").Trim().ToLowerInvariant();
        var phone = AuthController.NormalizePhone(req.Phone);
        if (email == "" && phone == "") return BadRequest(new { message = "اكتب إيميل أو رقم هاتف حتى يسجل بيه الشريك." });
        if ((req.Password ?? "").Length < 8) return BadRequest(new { message = "كلمة المرور لازم 8 أحرف على الأقل." });
        if (email != "" && await db.Users.AnyAsync(u => u.Email.ToLower() == email, ct))
            return Conflict(new { message = "هذا الإيميل مسجل لحساب ثاني." });
        if (phone != "" && await db.Users.AnyAsync(u => u.Phone == phone, ct))
            return Conflict(new { message = "هذا الرقم مسجل لحساب ثاني." });

        var partner = new Partner
        {
            Name = req.Name.Trim(),
            Note = (req.Note ?? "").Trim(),
            IsActive = req.IsActive,
            Scopes = scopes,
            User = new User
            {
                FullName = req.Name.Trim(),
                Email = email,
                Phone = phone,
                Role = "Partner",
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password),
                ReferralCode = "DSB" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant()
            }
        };
        db.Partners.Add(partner);
        await db.SaveChangesAsync(ct);
        await LogAsync("create", partner, "إضافة شريك", ct);
        return Ok(new { partner.Id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Update(Guid id, [FromBody] SavePartnerRequest req, CancellationToken ct)
    {
        var partner = await db.Partners.Include(p => p.User).Include(p => p.Scopes).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (partner is null) return NotFound(new { message = "الشريك غير موجود." });
        var (scopes, error) = await ReadScopesAsync(req, ct);
        if (error != null) return BadRequest(new { message = error });
        if (!string.IsNullOrEmpty(req.Password))
        {
            if (req.Password.Length < 8) return BadRequest(new { message = "كلمة المرور لازم 8 أحرف على الأقل." });
            partner.User!.PasswordHash = BCrypt.Net.BCrypt.HashPassword(req.Password);
        }

        partner.Name = partner.User!.FullName = req.Name.Trim();
        partner.Note = (req.Note ?? "").Trim();
        partner.IsActive = req.IsActive;
        db.PartnerScopes.RemoveRange(partner.Scopes);
        foreach (var s in scopes) s.PartnerId = partner.Id;
        db.PartnerScopes.AddRange(scopes);
        await db.SaveChangesAsync(ct);
        await LogAsync("update", partner, "تعديل شريك", ct);
        return Ok(new { partner.Id });
    }

    // حذف الشريك يسحب صلاحياته ويرجع حسابه زبون عادي. منتجاته تبقى بالمتجر.
    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Delete(Guid id, CancellationToken ct)
    {
        var partner = await db.Partners.Include(p => p.User).FirstOrDefaultAsync(p => p.Id == id, ct);
        if (partner is null) return NotFound(new { message = "الشريك غير موجود." });
        partner.User!.Role = "User";
        db.Partners.Remove(partner);
        await db.SaveChangesAsync(ct);
        await LogAsync("delete", partner, "حذف شريك", ct);
        return Ok(new { ok = true });
    }

    private async Task<(List<PartnerScope> Scopes, string? Error)> ReadScopesAsync(SavePartnerRequest req, CancellationToken ct)
    {
        var scopes = new List<PartnerScope>();
        if (string.IsNullOrWhiteSpace(req.Name)) return (scopes, "اسم الشريك مطلوب.");
        foreach (var market in (req.Scopes ?? new()).GroupBy(s => s.MarketId))
        {
            if (!await db.Markets.AnyAsync(m => m.Id == market.Key, ct)) return (scopes, "الدولة المختارة غير موجودة.");
            // دولة كاملة تغني عن اختيار أقسام منها.
            if (market.Any(s => s.CategoryId == null))
            {
                scopes.Add(new PartnerScope { MarketId = market.Key });
                continue;
            }
            var ids = market.Select(s => s.CategoryId!.Value).Distinct().ToList();
            var valid = await db.Categories.CountAsync(c => ids.Contains(c.Id) && c.MarketId == market.Key && c.ParentId == null && c.Section == "regular", ct);
            if (valid != ids.Count) return (scopes, "القسم المختار لا يتبع هذه الدولة.");
            scopes.AddRange(ids.Select(c => new PartnerScope { MarketId = market.Key, CategoryId = c }));
        }
        return scopes.Count == 0 ? (scopes, "اختر دولة أو قسم واحد على الأقل.") : (scopes, null);
    }

    private Task LogAsync(string action, Partner p, string title, CancellationToken ct)
        => AdminActivityWriter.LogAsync(db, User, action, "partner", p.Id.ToString(), $"{title}: {p.Name}", p.IsActive ? "فعال" : "موقوف", new { p.Name, p.IsActive }, ct);
}
