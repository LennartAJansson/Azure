using System.Security.Cryptography;
using System.Text;

namespace TelemetryFunctions;

/// <summary>
/// Kontrollerar headern x-device-key mot App Setting "DeviceKeys" (kommaseparerad lista).
/// Jämförelsen är tidskonstant. Nycklarna sätts av 01-deploy-functions.ps1 och ligger aldrig i kod.
/// Kväll 8 byter detta mot riktiga identiteter per enhet.
/// </summary>
public sealed class DeviceKeyValidator
{
    private readonly byte[][] _keys;

    public DeviceKeyValidator()
    {
        var raw = Environment.GetEnvironmentVariable("DeviceKeys") ?? "";
        _keys = raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(Encoding.UTF8.GetBytes)
            .ToArray();
    }

    public bool HasKeys => _keys.Length > 0;

    public bool IsValid(string? presented)
    {
        if (string.IsNullOrEmpty(presented)) return false;
        var bytes = Encoding.UTF8.GetBytes(presented);
        var ok = false;
        foreach (var key in _keys)
        {
            // Ingen tidig retur: kör alla jämförelser så att tiden inte avslöjar vilken nyckel som nästan stämde.
            ok |= bytes.Length == key.Length && CryptographicOperations.FixedTimeEquals(bytes, key);
        }
        return ok;
    }
}
