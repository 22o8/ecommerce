namespace Ecommerce.Api.Domain.Entities;

/// <summary>شريك أو شركة لها حساب دخول واحد وصلاحيات محددة.</summary>
public class Partner
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public User? User { get; set; }
    public string Name { get; set; } = "";
    public string Note { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public List<PartnerScope> Scopes { get; set; } = new();
}

/// <summary>صلاحية شريك: دولة كاملة إذا CategoryId فارغ، أو قسم رئيسي واحد داخلها.</summary>
public class PartnerScope
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid PartnerId { get; set; }
    public Partner? Partner { get; set; }
    public Guid MarketId { get; set; }
    public Guid? CategoryId { get; set; }
}
