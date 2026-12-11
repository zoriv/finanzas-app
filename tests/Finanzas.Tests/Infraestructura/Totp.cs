using System.Security.Cryptography;

namespace Finanzas.Tests;

/// <summary>
/// Generador de códigos TOTP (RFC 6238), el mismo algoritmo que usan Google Authenticator y similares.
/// Permite probar la verificación en dos pasos de extremo a extremo sin un móvil.
/// </summary>
public static class Totp
{
    /// <summary>Código de 6 cifras para la clave Base32 indicada en el instante actual (pasos de 30 s).</summary>
    public static string Code(string base32Key, DateTimeOffset? at = null)
    {
        var key = FromBase32(base32Key);
        var counter = (at ?? DateTimeOffset.UtcNow).ToUnixTimeSeconds() / 30;
        var message = BitConverter.GetBytes(counter);
        if (BitConverter.IsLittleEndian) Array.Reverse(message); // el contador va en big-endian

        var hash = HMACSHA1.HashData(key, message);
        var offset = hash[^1] & 0x0F; // "truncado dinámico" del RFC 4226
        var value = ((hash[offset] & 0x7F) << 24) | (hash[offset + 1] << 16) | (hash[offset + 2] << 8) | hash[offset + 3];
        return (value % 1_000_000).ToString("D6");
    }

    /// <summary>Decodifica Base32 (RFC 4648), ignorando espacios y relleno.</summary>
    private static byte[] FromBase32(string input)
    {
        const string alphabet = "ABCDEFGHIJKLMNOPQRSTUVWXYZ234567";
        var clean = input.Replace(" ", "").TrimEnd('=').ToUpperInvariant();
        var bytes = new List<byte>(clean.Length * 5 / 8);
        int buffer = 0, bits = 0;
        foreach (var c in clean)
        {
            buffer = (buffer << 5) | alphabet.IndexOf(c);
            bits += 5;
            if (bits >= 8) { bytes.Add((byte)(buffer >> (bits - 8))); bits -= 8; }
        }
        return [.. bytes];
    }
}
