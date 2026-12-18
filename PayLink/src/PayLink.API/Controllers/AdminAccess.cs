using System.Security.Cryptography;
using System.Text;

namespace PayLink.API.Controllers;

internal static class AdminAccess
{
    public static bool IsAuthorized(IConfiguration configuration, string? suppliedKey)
    {
        var configured = configuration["Admin:ApiKey"];
        if (string.IsNullOrWhiteSpace(configured) || string.IsNullOrEmpty(suppliedKey)) return false;
        var expected = Encoding.UTF8.GetBytes(configured);
        var supplied = Encoding.UTF8.GetBytes(suppliedKey);
        return expected.Length == supplied.Length && CryptographicOperations.FixedTimeEquals(expected, supplied);
    }
}
