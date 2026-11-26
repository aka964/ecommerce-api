namespace ECommerce.Domain.Catalog;

public enum ProductStatus
{
    /// <summary>Being prepared; not visible to customers.</summary>
    Draft,
    /// <summary>Visible and purchasable.</summary>
    Published,
    /// <summary>Withdrawn; kept for order history.</summary>
    Archived,
}
