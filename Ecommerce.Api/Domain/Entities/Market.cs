namespace Ecommerce.Api.Domain.Entities;

/// <summary>دولة أو سوق تجاري (كوريا، تايلند...). كل منتج وبراند وقسم يتبع سوقاً واحداً.</summary>
public class Market
{
    /// <summary>كوريا: السوق الذي تتبعه كل البيانات الموجودة قبل إضافة الأسواق.</summary>
    public static readonly Guid DefaultId = new("a0000000-0000-4000-8000-000000000001");

    public Guid Id { get; set; } = Guid.NewGuid();
    public string Code { get; set; } = "";
    public string NameAr { get; set; } = "";
    public string NameEn { get; set; } = "";
    public string FlagUrl { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
