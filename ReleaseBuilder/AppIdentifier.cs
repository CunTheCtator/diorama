using System;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Diorama.ReleaseBuilder;

public static class AppIdentifier
{
    public static string Create(string prefix, string title)
    {
        string name = string.Concat(title.Where(char.IsAsciiLetterOrDigit)).ToLowerInvariant();
        string hash = Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(title)))[..8];

        return $"{prefix}.{(name.Length == title.Length ? name : name + hash)}";
    }
}
