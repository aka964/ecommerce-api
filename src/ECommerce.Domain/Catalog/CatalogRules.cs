using ECommerce.Domain.Common;

namespace ECommerce.Domain.Catalog;

internal static class CatalogRules
{
    public static Result<string> ValidateName(string? name, int maxLength, Error error)
    {
        var trimmed = name?.Trim();
        return string.IsNullOrEmpty(trimmed) || trimmed.Length > maxLength ? error : trimmed;
    }
}
