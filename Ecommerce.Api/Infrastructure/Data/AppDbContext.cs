// Ecommerce.Api/Infrastructure/Data/AppDbContext.cs
using Ecommerce.Api.Domain.Entities;
using Microsoft.EntityFrameworkCore;

namespace Ecommerce.Api.Infrastructure.Data;

public class AppDbContext : DbContext
{
    public AppDbContext(DbContextOptions<AppDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<Product> Products => Set<Product>();

    // ✅ مهم جداً (كان ناقص ويسبب AppDbContext doesn't contain Brands)
    public DbSet<Brand> Brands => Set<Brand>();

    public DbSet<Market> Markets => Set<Market>();
    public DbSet<Partner> Partners => Set<Partner>();
    public DbSet<PartnerScope> PartnerScopes => Set<PartnerScope>();

    public DbSet<Service> Services => Set<Service>();
    public DbSet<ServicePackage> ServicePackages => Set<ServicePackage>();
    public DbSet<ServiceRequirementTemplate> ServiceRequirements => Set<ServiceRequirementTemplate>();
    public DbSet<ServiceRequest> ServiceRequests => Set<ServiceRequest>();
    public DbSet<ServiceRequestAnswer> ServiceRequestAnswers => Set<ServiceRequestAnswer>();
    public DbSet<Order> Orders => Set<Order>();
    public DbSet<OrderItem> OrderItems => Set<OrderItem>();
    public DbSet<Payment> Payments => Set<Payment>();
    public DbSet<ProductAsset> ProductAssets => Set<ProductAsset>();
    public DbSet<DownloadToken> DownloadTokens => Set<DownloadToken>();
    public DbSet<ProductImage> ProductImages => Set<ProductImage>();
    public DbSet<Favorite> Favorites => Set<Favorite>();
    public DbSet<ProductView> ProductViews => Set<ProductView>();
    public DbSet<SiteVisit> SiteVisits => Set<SiteVisit>();

    // ✅ Appearance / Ads
    public DbSet<AppearanceConfig> AppearanceConfigs => Set<AppearanceConfig>();
    public DbSet<AppearanceAd> AppearanceAds => Set<AppearanceAd>();

    // ✅ Ads (منفصلة عن Appearance)
    public DbSet<Ad> Ads => Set<Ad>();
    public DbSet<Coupon> Coupons => Set<Coupon>();
    public DbSet<CouponUsage> CouponUsages => Set<CouponUsage>();
    public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
    public DbSet<CategoryDefinition> Categories => Set<CategoryDefinition>();
    public DbSet<PointsWallet> PointsWallets => Set<PointsWallet>();
    public DbSet<PointsTransaction> PointsTransactions => Set<PointsTransaction>();
    public DbSet<Referral> Referrals => Set<Referral>();
    public DbSet<UserGift> UserGifts => Set<UserGift>();
    public DbSet<ProductPackage> ProductPackages => Set<ProductPackage>();
    public DbSet<ProductPackageItem> ProductPackageItems => Set<ProductPackageItem>();
    public DbSet<AdminActivity> AdminActivities => Set<AdminActivity>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.Email)
            .IsUnique()
            .HasFilter("\"Email\" IS NOT NULL AND btrim(\"Email\") <> ''");

        modelBuilder.Entity<User>()
            .Property(u => u.Email)
            .HasMaxLength(200);

        modelBuilder.Entity<User>()
            .Property(u => u.Role)
            .HasMaxLength(50);
        modelBuilder.Entity<User>()
            .HasIndex(u => u.Phone);

        modelBuilder.Entity<User>()
            .HasIndex(u => u.ReferralCode);

        modelBuilder.Entity<User>()
            .Property(u => u.ReferralCode)
            .HasMaxLength(24)
            .HasDefaultValue("");


        // =========================
        // ✅ Markets & Partners
        // =========================
        modelBuilder.Entity<Market>().HasIndex(m => m.Code).IsUnique();
        modelBuilder.Entity<Product>().HasOne<Market>().WithMany().HasForeignKey(p => p.MarketId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Brand>().HasOne<Market>().WithMany().HasForeignKey(b => b.MarketId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<CategoryDefinition>().HasOne<Market>().WithMany().HasForeignKey(c => c.MarketId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Ad>().HasOne<Market>().WithMany().HasForeignKey(a => a.MarketId).OnDelete(DeleteBehavior.Restrict);
        modelBuilder.Entity<Coupon>().HasOne<Market>().WithMany().HasForeignKey(c => c.MarketId).OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<Partner>().HasIndex(p => p.UserId).IsUnique();
        modelBuilder.Entity<Partner>().HasOne(p => p.User).WithMany().HasForeignKey(p => p.UserId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<Partner>().HasMany(p => p.Scopes).WithOne(s => s.Partner).HasForeignKey(s => s.PartnerId).OnDelete(DeleteBehavior.Cascade);
        // حذف القسم يحذف الصلاحية، ولا يحولها أبداً إلى صلاحية على الدولة كاملة.
        modelBuilder.Entity<PartnerScope>().HasOne<CategoryDefinition>().WithMany().HasForeignKey(s => s.CategoryId).OnDelete(DeleteBehavior.Cascade);
        modelBuilder.Entity<PartnerScope>().HasOne<Market>().WithMany().HasForeignKey(s => s.MarketId).OnDelete(DeleteBehavior.Restrict);

        // Product - Images relation
        modelBuilder.Entity<Product>()
            .HasMany(p => p.Images)
            .WithOne(i => i.Product)
            .HasForeignKey(i => i.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProductImage>()
            .Property(x => x.Url)
            .HasMaxLength(2000);

        modelBuilder.Entity<Product>()
            .Property(p => p.Brand)
            .HasMaxLength(120)
            .HasDefaultValue("Unspecified");

        modelBuilder.Entity<Product>()
            .Property(p => p.Category)
            .HasMaxLength(80)
            .HasDefaultValue("general");

        modelBuilder.Entity<Product>()
            .Property(p => p.SubCategory)
            .HasMaxLength(120)
            .HasDefaultValue("");

        modelBuilder.Entity<Product>()
            .Property(p => p.ProblemSubCategory)
            .HasMaxLength(120)
            .HasDefaultValue("");

        modelBuilder.Entity<Product>()
            .Property(p => p.StockQuantity)
            .HasDefaultValue(100);

        modelBuilder.Entity<Product>()
            .Property(p => p.LowStockThreshold)
            .HasDefaultValue(5);

        modelBuilder.Entity<Product>()
            .Property(p => p.IsCouponAllowed)
            .HasDefaultValue(true);

        modelBuilder.Entity<Product>()
            .HasIndex(p => new { p.Category, p.SubCategory, p.IsPublished });

        modelBuilder.Entity<Product>()
            .HasIndex(p => new { p.ProblemCategory, p.ProblemSubCategory, p.IsPublished });

        modelBuilder.Entity<Product>()
            .Property(x => x.RatingAvg)
            .HasPrecision(3, 2); // مثل 4.50

        // =========================
        // ✅ Favorites & Views
        // =========================
        modelBuilder.Entity<Favorite>()
            .HasIndex(f => new { f.UserId, f.ProductId })
            .IsUnique();

        modelBuilder.Entity<ProductView>()
            .HasIndex(v => new { v.ProductId, v.CreatedAt });

        modelBuilder.Entity<SiteVisit>()
            .HasIndex(v => v.CreatedAt);

        // =========================
        // ✅ Brand config
        // =========================
        modelBuilder.Entity<Brand>()
            .HasIndex(b => b.Slug)
            .IsUnique();

        modelBuilder.Entity<Brand>()
            .Property(b => b.Slug)
            .HasMaxLength(80);

        modelBuilder.Entity<Brand>()
            .Property(b => b.Name)
            .HasMaxLength(120);

        modelBuilder.Entity<Brand>()
            .Property(b => b.Description)
            .HasMaxLength(400);

        modelBuilder.Entity<Brand>()
            .Property(b => b.LogoUrl)
            .HasMaxLength(400);

        // =========================
        // ✅ Appearance / Ads
        // =========================
        modelBuilder.Entity<AppearanceConfig>()
            .Property(x => x.EnabledThemesJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<AppearanceConfig>()
            .Property(x => x.EnabledEffectsJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<AppearanceConfig>()
            .HasMany(x => x.Ads)
            .WithOne(x => x.AppearanceConfig)
            .HasForeignKey(x => x.AppearanceConfigId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AppearanceAd>()
            .HasIndex(x => new { x.AppearanceConfigId, x.SortOrder });

        modelBuilder.Entity<AppearanceAd>()
            .Property(x => x.ImageUrl)
            .HasMaxLength(2000);

        modelBuilder.Entity<AppearanceAd>()
            .Property(x => x.LinkUrl)
            .HasMaxLength(1000);

        // =========================
        // ✅ Ads (منفصلة)
        // =========================
        modelBuilder.Entity<Ad>()
            .Property(x => x.Placement)
            .HasMaxLength(120);

        modelBuilder.Entity<Ad>()
            .Property(x => x.ImageUrl)
            .HasMaxLength(2000);

        modelBuilder.Entity<Ad>()
            .Property(x => x.LinkUrl)
            .HasMaxLength(1000);

        modelBuilder.Entity<Ad>()
            .Property(x => x.ImageUrlsJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<Ad>()
            .Property(x => x.WelcomeCouponCode)
            .HasMaxLength(80);

        modelBuilder.Entity<Ad>()
            .HasIndex(x => new { x.Type, x.Placement, x.SortOrder });

        modelBuilder.Entity<ProductReview>()
            .Property(x => x.Comment)
            .HasMaxLength(1500);

        modelBuilder.Entity<ProductReview>()
            .Property(x => x.ReviewerName)
            .HasMaxLength(160);

        modelBuilder.Entity<ProductReview>()
            .Property(x => x.Status)
            .HasMaxLength(40)
            .HasDefaultValue("Approved");

        modelBuilder.Entity<ProductReview>()
            .Property(x => x.ImageUrlsJson)
            .HasColumnType("jsonb");

        modelBuilder.Entity<ProductReview>()
            .HasIndex(x => new { x.ProductId, x.Status, x.CreatedAt });


        modelBuilder.Entity<ProductReview>()
            .HasIndex(x => new { x.ProductId, x.UserId })
            .IsUnique();

        modelBuilder.Entity<ProductReview>()
            .HasIndex(x => new { x.ProductId, x.CreatedAt });

        modelBuilder.Entity<ProductReview>()
            .HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProductReview>()
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<Coupon>()
            .HasIndex(x => x.Code)
            .IsUnique();

        modelBuilder.Entity<Coupon>()
            .Property(x => x.Code)
            .HasMaxLength(80);

        modelBuilder.Entity<Coupon>()
            .Property(x => x.Title)
            .HasMaxLength(160);

        modelBuilder.Entity<Order>()
            .Property(x => x.CouponCode)
            .HasMaxLength(80);

        modelBuilder.Entity<Order>()
            .Property(x => x.ProfitIqd)
            .HasPrecision(18, 2);

        modelBuilder.Entity<Order>()
            .Property(x => x.ProfitUsd)
            .HasPrecision(18, 2);


        modelBuilder.Entity<CouponUsage>()
            .Property(x => x.DeviceKeyHash)
            .HasMaxLength(128);

        modelBuilder.Entity<CouponUsage>()
            .HasIndex(x => new { x.CouponId, x.DeviceKeyHash })
            .IsUnique();

        modelBuilder.Entity<CouponUsage>()
            .HasIndex(x => new { x.CouponId, x.UserId });

        modelBuilder.Entity<CategoryDefinition>()
            .ToTable("Categories");

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.Key)
            .HasMaxLength(80);

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.NameAr)
            .HasMaxLength(120);

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.NameEn)
            .HasMaxLength(120);

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.DescriptionAr)
            .HasMaxLength(300);

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.DescriptionEn)
            .HasMaxLength(300);

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.ImageUrl)
            .HasMaxLength(2000);

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.Section)
            .HasMaxLength(30)
            .HasDefaultValue("regular");

        modelBuilder.Entity<CategoryDefinition>()
            .Property(x => x.HasDetailSections)
            .HasDefaultValue(false);

        modelBuilder.Entity<CategoryDefinition>()
            .HasIndex(x => new { x.MarketId, x.Key })
            .IsUnique();

        modelBuilder.Entity<CategoryDefinition>()
            .HasIndex(x => new { x.Section, x.ParentId, x.SortOrder });

        modelBuilder.Entity<Order>()
            .Property(x => x.DeliveryFeeIqd)
            .HasPrecision(18, 2);

        modelBuilder.Entity<Order>()
            .Property(x => x.DeliveryFeeUsd)
            .HasPrecision(18, 2);

        modelBuilder.Entity<Order>()
            .Property(x => x.CustomerNote)
            .HasMaxLength(1000);

        modelBuilder.Entity<Order>()
            .Property(x => x.AdminNote)
            .HasMaxLength(1000);

        modelBuilder.Entity<PointsWallet>()
            .HasIndex(x => x.UserId)
            .IsUnique();

        modelBuilder.Entity<PointsWallet>()
            .HasOne(x => x.User)
            .WithMany()
            .HasForeignKey(x => x.UserId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<PointsTransaction>()
            .Property(x => x.Type)
            .HasMaxLength(40);

        modelBuilder.Entity<PointsTransaction>()
            .Property(x => x.Note)
            .HasMaxLength(1000);

        modelBuilder.Entity<PointsTransaction>()
            .HasIndex(x => new { x.UserId, x.CreatedAtUtc });

        modelBuilder.Entity<Referral>()
            .Property(x => x.ReferralCode)
            .HasMaxLength(24);

        modelBuilder.Entity<Referral>()
            .HasIndex(x => x.ReferredUserId)
            .IsUnique();

        modelBuilder.Entity<Referral>()
            .HasIndex(x => new { x.ReferrerUserId, x.CreatedAtUtc });

        modelBuilder.Entity<UserGift>()
            .Property(x => x.Title)
            .HasMaxLength(160);

        modelBuilder.Entity<UserGift>()
            .Property(x => x.Message)
            .HasMaxLength(1000);

        modelBuilder.Entity<UserGift>()
            .HasIndex(x => new { x.UserId, x.CreatedAtUtc });

        modelBuilder.Entity<ProductPackage>()
            .HasIndex(x => x.Slug)
            .IsUnique();

        modelBuilder.Entity<ProductPackage>()
            .Property(x => x.Slug)
            .HasMaxLength(160);

        modelBuilder.Entity<ProductPackage>()
            .Property(x => x.NameAr)
            .HasMaxLength(180);

        modelBuilder.Entity<ProductPackage>()
            .Property(x => x.NameEn)
            .HasMaxLength(180);

        modelBuilder.Entity<ProductPackage>()
            .Property(x => x.CoverUrl)
            .HasMaxLength(2000);

        modelBuilder.Entity<ProductPackage>()
            .Property(x => x.MediaType)
            .HasMaxLength(20);

        modelBuilder.Entity<ProductPackage>()
            .Property(x => x.SliderPlacement)
            .HasMaxLength(40);

        modelBuilder.Entity<ProductPackage>()
            .HasMany(x => x.Items)
            .WithOne(x => x.ProductPackage)
            .HasForeignKey(x => x.ProductPackageId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<ProductPackageItem>()
            .HasOne(x => x.Product)
            .WithMany()
            .HasForeignKey(x => x.ProductId)
            .OnDelete(DeleteBehavior.Restrict);

        modelBuilder.Entity<ProductPackageItem>()
            .HasIndex(x => new { x.ProductPackageId, x.ProductId })
            .IsUnique();

        modelBuilder.Entity<AdminActivity>()
            .Property(x => x.Action)
            .HasMaxLength(80);

        modelBuilder.Entity<AdminActivity>()
            .Property(x => x.EntityType)
            .HasMaxLength(80);

        modelBuilder.Entity<AdminActivity>()
            .Property(x => x.EntityId)
            .HasMaxLength(120);

        modelBuilder.Entity<AdminActivity>()
            .Property(x => x.AdminEmail)
            .HasMaxLength(220);

        modelBuilder.Entity<AdminActivity>()
            .HasIndex(x => x.CreatedAtUtc);

        modelBuilder.Entity<AdminActivity>()
            .HasIndex(x => new { x.EntityType, x.Action, x.CreatedAtUtc });


    }
}
