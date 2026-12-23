using System.Security.Cryptography;
using System.Text;
using Microsoft.IdentityModel.Tokens;

namespace Ecommerce.Api.Infrastructure.Auth;

/// <summary>
/// مفتاح توقيع واحد للتحقق من التوكن وإصداره.
/// يُقرأ من Jwt__Key أو JWT_SECRET أو JWT_KEY ولا يُكتب داخل الكود.
/// </summary>
public sealed class JwtSigningKey
{
    private const int MinBytes = 32;

    public SymmetricSecurityKey Key { get; }

    private JwtSigningKey(byte[] bytes) => Key = new SymmetricSecurityKey(bytes);

    public static JwtSigningKey Resolve(IConfiguration config)
    {
        var bytes = new[] { config["Jwt:Key"], config["JWT_SECRET"], config["JWT_KEY"] }
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .Select(x => Encoding.UTF8.GetBytes(x!.Trim()))
            .FirstOrDefault(x => x.Length >= MinBytes);

        if (bytes is null)
        {
            Console.WriteLine($"⚠️ JWT key is missing or shorter than {MinBytes} bytes. Set Jwt__Key. Using a temporary key: every restart signs all users out.");
            bytes = RandomNumberGenerator.GetBytes(64);
        }

        return new JwtSigningKey(bytes);
    }
}
