using Ecommerce.Api.Domain.Entities;

namespace Ecommerce.Api.Infrastructure;

/// <summary>سعر المنتج بعد خصمه، بنفس المعادلة المستخدمة في عرض المنتجات.</summary>
public static class ProductPricing
{
    public static decimal FinalIqd(Product p) => Apply(p.PriceIqd, p.DiscountPercent);
    public static decimal FinalUsd(Product p) => Apply(p.PriceUsd, p.DiscountPercent);

    private static decimal Apply(decimal price, int discountPercent) =>
        discountPercent > 0 ? Math.Round(price * (100m - discountPercent) / 100m, 2) : price;
}
