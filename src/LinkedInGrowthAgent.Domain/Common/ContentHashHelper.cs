using System.Security.Cryptography;
using System.Text;

namespace LinkedInGrowthAgent.Domain.Common;

public static class ContentHashHelper
{
    public static string ComputePostVersionHash(
        string title,
        string openingHook,
        string mainContent,
        string practicalExample,
        string callToAction,
        string? suggestedVisual)
    {
        var canonical = string.Join("\n---\n",
            (title ?? string.Empty).Trim(),
            (openingHook ?? string.Empty).Trim(),
            (mainContent ?? string.Empty).Trim(),
            (practicalExample ?? string.Empty).Trim(),
            (callToAction ?? string.Empty).Trim(),
            (suggestedVisual ?? string.Empty).Trim());

        var bytes = SHA256.HashData(Encoding.UTF8.GetBytes(canonical));
        return Convert.ToHexString(bytes).ToLowerInvariant();
    }
}
