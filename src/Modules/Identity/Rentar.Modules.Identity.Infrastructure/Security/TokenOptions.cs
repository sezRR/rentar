using System.Text;

namespace Rentar.Modules.Identity.Infrastructure.Security;

public class TokenOptions
{
    public const string SectionName = "TokenOptions";

    /// <summary>HMAC-SHA256 needs a key of at least 256 bits.</summary>
    public const int MinSecurityKeyBytes = 32;

    public string Audience { get; set; } = "";
    public string Issuer { get; set; } = "";
    public int AccessTokenExpiration { get; set; }

    /// <summary>
    /// Signs and checks every token. Only Development has one in its settings; any other environment must be given its
    /// own, so a deployment never signs with a key that is public in the repository.
    /// </summary>
    public string SecurityKey { get; set; } = "";

    public static bool IsStrongEnough(string securityKey)
    {
        return securityKey is not null && Encoding.UTF8.GetByteCount(securityKey) >= MinSecurityKeyBytes;
    }
}
