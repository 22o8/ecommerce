using Microsoft.Extensions.Caching.Memory;

namespace Ecommerce.Api.Infrastructure.SkinCheck;

/// <summary>
/// كل فحص يكلف مبلغ، لذلك إله حد يومي للزبون وحد يومي للمتجر كله.
/// العداد بالذاكرة ويتصفر إذا انعاد تشغيل السيرفر. حد الصرف الحقيقي ينحط بحساب Anthropic نفسه.
/// </summary>
public sealed class SkinCheckQuota(IMemoryCache cache, IConfiguration config)
{
    private readonly object _gate = new();
    private int PerUser => config.GetValue("SkinCheck:DailyPerUser", 5);
    private int Total => config.GetValue("SkinCheck:DailyTotal", 100);

    private static string Day => DateTime.UtcNow.ToString("yyyyMMdd");
    private int Read(string key) => cache.TryGetValue(key, out int n) ? n : 0;
    private void Write(string key, int n) => cache.Set(key, n, TimeSpan.FromHours(25));

    /// <summary>يحجز فحص واحد قبل إرسال الصورة، حتى ما تعدي طلبات متوازية فوق الحد.</summary>
    public (bool Ok, bool StoreFull, Action Refund) Take(Guid userId)
    {
        string user = $"skin:{Day}:{userId}", all = $"skin:{Day}";
        lock (_gate)
        {
            int u = Read(user), a = Read(all);
            if (u >= PerUser) return (false, false, () => { });
            if (a >= Total) return (false, true, () => { });
            Write(user, u + 1);
            Write(all, a + 1);
        }
        return (true, false, () =>
        {
            lock (_gate)
            {
                Write(user, Math.Max(0, Read(user) - 1));
                Write(all, Math.Max(0, Read(all) - 1));
            }
        });
    }
}
