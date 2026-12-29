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
    /// <summary>اسم المتجر مثل RAMA Thai. فارغ = يظهر اسم الدولة.</summary>
    public string StoreName { get; set; } = "";
    public string FlagUrl { get; set; } = "";
    /// <summary>شعار المتجر. فارغ بالمتجر الأساسي = شعار الموقع.</summary>
    public string LogoUrl { get; set; } = "";
    /// <summary>صورة بطاقة المتجر بواجهة اختيار الدولة.</summary>
    public string CoverUrl { get; set; } = "";
    public int SortOrder { get; set; }
    public bool IsActive { get; set; } = true;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
