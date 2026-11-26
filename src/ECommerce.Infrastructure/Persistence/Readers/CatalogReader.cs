using ECommerce.Application.Abstractions;
using ECommerce.Domain.Catalog;
using Microsoft.EntityFrameworkCore;

namespace ECommerce.Infrastructure.Persistence.Readers;

internal sealed class CatalogReader(AppDbContext db) : ICatalogReader
{
    public async Task<IReadOnlyList<BrandDto>> ListBrandsAsync(CancellationToken cancellationToken) =>
        await db.Brands.AsNoTracking().OrderBy(b => b.Name).Select(b => new BrandDto(b.Id.Value, b.Name)).ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<CategoryDto>> ListCategoriesAsync(CancellationToken cancellationToken) =>
        await db.Categories.AsNoTracking().OrderBy(c => c.Name).Select(c => new CategoryDto(c.Id.Value, c.Name)).ToListAsync(cancellationToken);

    public async Task<PagedResult<ProductSummaryDto>> SearchProductsAsync(ProductSearch search, CancellationToken cancellationToken)
    {
        var query = db.Products.AsNoTracking();

        if (!search.IncludeUnpublished)
            query = query.Where(p => p.Status == ProductStatus.Published);
        if (!string.IsNullOrWhiteSpace(search.Text))
            query = query.Where(p => EF.Functions.ILike(p.Name, $"%{EscapeLike(search.Text.Trim())}%"));
        if (search.BrandId is { } brandId)
            query = query.Where(p => p.BrandId == new BrandId(brandId));
        if (search.CategoryId is { } categoryId)
            query = query.Where(p => p.CategoryId == new CategoryId(categoryId));
        if (search.MinPrice is { } min)
            query = query.Where(p => p.Price.Amount >= min);
        if (search.MaxPrice is { } max)
            query = query.Where(p => p.Price.Amount <= max);

        var total = await query.CountAsync(cancellationToken);

        var rows = await query
            .OrderBy(p => p.Name).ThenBy(p => p.Id)
            .Skip((search.Page - 1) * search.PageSize)
            .Take(search.PageSize)
            .Select(p => new
            {
                p.Id,
                p.Name,
                Brand = db.Brands.Where(b => b.Id == p.BrandId).Select(b => b.Name).First(),
                Category = db.Categories.Where(c => c.Id == p.CategoryId).Select(c => c.Name).First(),
                p.Price.Amount,
                p.Price.Currency,
                p.DiscountPercent,
                Images = EF.Property<List<string>>(p, "_images"),
                InStock = p.Variants.Any(v => v.StockOnHand > 0),
            })
            .ToListAsync(cancellationToken);

        var items = rows.Select(r => new ProductSummaryDto(
            r.Id.Value, r.Name, r.Brand, r.Category, r.Amount, Discounted(r.Amount, r.DiscountPercent), r.Currency,
            r.DiscountPercent, r.Images.FirstOrDefault(), r.InStock)).ToList();

        return new PagedResult<ProductSummaryDto>(items, search.Page, search.PageSize, total);
    }

    public async Task<ProductDetailsDto?> GetProductAsync(ProductId id, bool includeUnpublished, CancellationToken cancellationToken)
    {
        var product = await db.Products.AsNoTracking()
            .Include(p => p.Variants)
            .FirstOrDefaultAsync(p => p.Id == id && (includeUnpublished || p.Status == ProductStatus.Published), cancellationToken);
        if (product is null)
            return null;

        var brand = await db.Brands.AsNoTracking().Where(b => b.Id == product.BrandId).Select(b => b.Name).FirstAsync(cancellationToken);
        var category = await db.Categories.AsNoTracking().Where(c => c.Id == product.CategoryId).Select(c => c.Name).FirstAsync(cancellationToken);

        return new ProductDetailsDto(
            product.Id.Value, product.Name, product.Description,
            product.BrandId.Value, brand, product.CategoryId.Value, category,
            product.Price.Amount, product.UnitPrice.Amount, product.Price.Currency, product.DiscountPercent,
            product.Status.ToString(), product.Images,
            [.. product.Variants.OrderBy(v => v.Size).ThenBy(v => v.Color)
                .Select(v => new VariantDto(v.Id.Value, v.Sku, v.Size, v.Color, v.StockOnHand))]);
    }

    private static decimal Discounted(decimal amount, int percent) =>
        decimal.Round(amount * (100 - percent) / 100m, 2, MidpointRounding.ToEven);

    private static string EscapeLike(string text) =>
        text.Replace(@"\", @"\\", StringComparison.Ordinal)
            .Replace("%", @"\%", StringComparison.Ordinal)
            .Replace("_", @"\_", StringComparison.Ordinal);
}
