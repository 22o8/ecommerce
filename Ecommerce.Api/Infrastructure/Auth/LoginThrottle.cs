using Microsoft.Extensions.Caching.Memory;

namespace Ecommerce.Api.Infrastructure.Auth;

/// <summary>
/// يوقف تخمين كلمة المرور: يحسب المحاولات الفاشلة فقط، والدخول الناجح يصفّر عداد الحساب.
/// الحد على (الحساب + عنوان الجهاز) حتى ما يكدر أحد يقفل حساب غيره من جهاز ثاني.
/// </summary>
public sealed class LoginThrottle(IMemoryCache cache)
{
    private const int PerAccount = 8;
    // شبكات الموبايل تشارك عنوان واحد بين زبائن كثيرين، لذلك حد العنوان أوسع.
    private const int PerAddress = 100;
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(15);

    private sealed class Counter { public int Value; }

    private static string AccountKey(string ip, string account) => $"login:{ip}|{account.Trim().ToLowerInvariant()}";
    private static string AddressKey(string ip) => $"login:{ip}";

    public bool IsBlocked(string ip, string account)
        => Read(AccountKey(ip, account)) >= PerAccount || Read(AddressKey(ip)) >= PerAddress;

    public void Failed(string ip, string account)
    {
        Add(AccountKey(ip, account));
        Add(AddressKey(ip));
    }

    public void Succeeded(string ip, string account) => cache.Remove(AccountKey(ip, account));

    private int Read(string key) => cache.TryGetValue(key, out Counter? c) ? Volatile.Read(ref c!.Value) : 0;

    private void Add(string key)
    {
        var counter = cache.GetOrCreate(key, e =>
        {
            e.AbsoluteExpirationRelativeToNow = Window;
            return new Counter();
        })!;
        Interlocked.Increment(ref counter.Value);
    }
}

public static class ClientAddress
{
    /// <summary>السيرفر خلف Cloudflare عند Render، وهو يكتب هذا الهيدر بنفسه فما يكدر الزائر يزوّره.</summary>
    public static string Of(HttpContext ctx)
    {
        var cf = ctx.Request.Headers["CF-Connecting-IP"].ToString();
        return cf.Length is > 0 and <= 64 ? cf : ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
    }
}
