using ECommerce.Application.Abstractions;
using ECommerce.Application.Behaviors;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Catalog;

// ── Queries ──────────────────────────────────────────────────────────────────

public sealed record SearchProductsQuery(
    string? Text, Guid? BrandId, Guid? CategoryId, decimal? MinPrice, decimal? MaxPrice, int Page = 1, int PageSize = 20)
    : IQuery<Result<PagedResult<ProductSummaryDto>>>;

public sealed class SearchProductsValidator : AbstractValidator<SearchProductsQuery>
{
    public const int MaxPageSize = 50;

    public SearchProductsValidator()
    {
        RuleFor(x => x.Text).MaximumLength(100);
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1);
        RuleFor(x => x.PageSize).InclusiveBetween(1, MaxPageSize);
        RuleFor(x => x.MinPrice).GreaterThanOrEqualTo(0).When(x => x.MinPrice.HasValue);
        RuleFor(x => x.MaxPrice).GreaterThanOrEqualTo(x => x.MinPrice ?? 0).When(x => x.MaxPrice.HasValue);
    }
}

public sealed class SearchProductsHandler(ICatalogReader reader, ICurrentUser currentUser)
    : IQueryHandler<SearchProductsQuery, Result<PagedResult<ProductSummaryDto>>>
{
    public async ValueTask<Result<PagedResult<ProductSummaryDto>>> Handle(SearchProductsQuery query, CancellationToken cancellationToken) =>
        Result<PagedResult<ProductSummaryDto>>.Success(await reader.SearchProductsAsync(
            new ProductSearch(query.Text, query.BrandId, query.CategoryId, query.MinPrice, query.MaxPrice,
                IncludeUnpublished: currentUser.IsAdmin, query.Page, query.PageSize),
            cancellationToken));
}

public sealed record GetProductQuery(Guid ProductId) : IQuery<Result<ProductDetailsDto>>;

public sealed class GetProductHandler(ICatalogReader reader, ICurrentUser currentUser)
    : IQueryHandler<GetProductQuery, Result<ProductDetailsDto>>
{
    public async ValueTask<Result<ProductDetailsDto>> Handle(GetProductQuery query, CancellationToken cancellationToken)
    {
        // Customers only see published products; drafts look like they do not exist.
        var product = await reader.GetProductAsync(new ProductId(query.ProductId), includeUnpublished: currentUser.IsAdmin, cancellationToken);
        return product is null ? CatalogErrors.ProductNotFound : product;
    }
}

// ── Admin commands ───────────────────────────────────────────────────────────

public sealed record CreateProductCommand(
    string Name, string? Description, Guid BrandId, Guid CategoryId, decimal Price, string Currency = Money.DefaultCurrency)
    : ICommand<Result<Guid>>, IAdminOnly;

public sealed class CreateProductValidator : AbstractValidator<CreateProductCommand>
{
    public CreateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(Product.DescriptionMaxLength);
        RuleFor(x => x.Price).GreaterThan(0).LessThan(1_000_000);
        RuleFor(x => x.Currency).NotEmpty().Length(3);
    }
}

public sealed class CreateProductHandler(
    IProductRepository products,
    IBrandRepository brands,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork) : ICommandHandler<CreateProductCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(CreateProductCommand command, CancellationToken cancellationToken)
    {
        var brandId = new BrandId(command.BrandId);
        var categoryId = new CategoryId(command.CategoryId);
        if (await brands.GetByIdAsync(brandId, cancellationToken) is null)
            return CatalogErrors.BrandNotFound;
        if (await categories.GetByIdAsync(categoryId, cancellationToken) is null)
            return CatalogErrors.CategoryNotFound;

        var price = Money.Create(command.Price, command.Currency.ToUpperInvariant());
        if (price.IsFailure)
            return price.Error;

        var product = Product.Create(command.Name, command.Description, brandId, categoryId, price.Value);
        if (product.IsFailure)
            return product.Error;

        products.Add(product.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return product.Value.Id.Value;
    }
}

public sealed record UpdateProductCommand(Guid ProductId, string Name, string? Description, Guid BrandId, Guid CategoryId)
    : ICommand<Result>, IAdminOnly;

public sealed class UpdateProductValidator : AbstractValidator<UpdateProductCommand>
{
    public UpdateProductValidator()
    {
        RuleFor(x => x.Name).NotEmpty().MaximumLength(Product.NameMaxLength);
        RuleFor(x => x.Description).MaximumLength(Product.DescriptionMaxLength);
    }
}

public sealed class UpdateProductHandler(
    IProductRepository products,
    IBrandRepository brands,
    ICategoryRepository categories,
    IUnitOfWork unitOfWork) : ICommandHandler<UpdateProductCommand, Result>
{
    public async ValueTask<Result> Handle(UpdateProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        var brandId = new BrandId(command.BrandId);
        var categoryId = new CategoryId(command.CategoryId);
        if (await brands.GetByIdAsync(brandId, cancellationToken) is null)
            return CatalogErrors.BrandNotFound;
        if (await categories.GetByIdAsync(categoryId, cancellationToken) is null)
            return CatalogErrors.CategoryNotFound;

        return await SaveIf(product.UpdateDetails(command.Name, command.Description, brandId, categoryId), unitOfWork, cancellationToken);
    }

    internal static async Task<Result> SaveIf(Result outcome, IUnitOfWork unitOfWork, CancellationToken cancellationToken)
    {
        if (outcome.IsSuccess)
            await unitOfWork.SaveChangesAsync(cancellationToken);
        return outcome;
    }
}

public sealed record ChangeProductPriceCommand(Guid ProductId, decimal Price, int DiscountPercent) : ICommand<Result>, IAdminOnly;

public sealed class ChangeProductPriceValidator : AbstractValidator<ChangeProductPriceCommand>
{
    public ChangeProductPriceValidator()
    {
        RuleFor(x => x.Price).GreaterThan(0).LessThan(1_000_000);
        RuleFor(x => x.DiscountPercent).InclusiveBetween(0, Product.MaxDiscountPercent);
    }
}

public sealed class ChangeProductPriceHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<ChangeProductPriceCommand, Result>
{
    public async ValueTask<Result> Handle(ChangeProductPriceCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        var price = Money.Create(command.Price, product.Price.Currency);
        if (price.IsFailure)
            return price.Error;

        var changed = product.ChangePrice(price.Value);
        if (changed.IsFailure)
            return changed;

        return await UpdateProductHandler.SaveIf(product.ApplyDiscount(command.DiscountPercent), unitOfWork, cancellationToken);
    }
}

public sealed record AddVariantCommand(Guid ProductId, string Sku, string Size, string Color, int InitialStock)
    : ICommand<Result<Guid>>, IAdminOnly;

public sealed class AddVariantValidator : AbstractValidator<AddVariantCommand>
{
    public AddVariantValidator()
    {
        RuleFor(x => x.Sku).NotEmpty().MaximumLength(ProductVariant.SkuMaxLength);
        RuleFor(x => x.Size).NotEmpty().MaximumLength(ProductVariant.OptionMaxLength);
        RuleFor(x => x.Color).NotEmpty().MaximumLength(ProductVariant.OptionMaxLength);
        RuleFor(x => x.InitialStock).InclusiveBetween(0, 100_000);
    }
}

public sealed class AddVariantHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<AddVariantCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(AddVariantCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        // SKUs are unique across the whole catalog, not just within one product.
        if (await products.SkuExistsAsync(command.Sku.Trim().ToUpperInvariant(), cancellationToken))
            return CatalogErrors.DuplicateSku;

        var variant = product.AddVariant(command.Sku, command.Size, command.Color, command.InitialStock);
        if (variant.IsFailure)
            return variant.Error;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return variant.Value.Value;
    }
}

public sealed record RestockVariantCommand(Guid ProductId, Guid VariantId, int Quantity) : ICommand<Result>, IAdminOnly;

public sealed class RestockVariantValidator : AbstractValidator<RestockVariantCommand>
{
    public RestockVariantValidator() => RuleFor(x => x.Quantity).InclusiveBetween(1, 100_000);
}

public sealed class RestockVariantHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<RestockVariantCommand, Result>
{
    public async ValueTask<Result> Handle(RestockVariantCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        return await UpdateProductHandler.SaveIf(product.Restock(new VariantId(command.VariantId), command.Quantity), unitOfWork, cancellationToken);
    }
}

public sealed record AddProductImageCommand(Guid ProductId, string Url) : ICommand<Result>, IAdminOnly;

public sealed class AddProductImageValidator : AbstractValidator<AddProductImageCommand>
{
    public AddProductImageValidator() => RuleFor(x => x.Url).NotEmpty().MaximumLength(500);
}

public sealed class AddProductImageHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<AddProductImageCommand, Result>
{
    public async ValueTask<Result> Handle(AddProductImageCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        return await UpdateProductHandler.SaveIf(product.AddImage(command.Url), unitOfWork, cancellationToken);
    }
}

public sealed record PublishProductCommand(Guid ProductId) : ICommand<Result>, IAdminOnly;

public sealed class PublishProductHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<PublishProductCommand, Result>
{
    public async ValueTask<Result> Handle(PublishProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        return await UpdateProductHandler.SaveIf(product.Publish(), unitOfWork, cancellationToken);
    }
}

public sealed record ArchiveProductCommand(Guid ProductId) : ICommand<Result>, IAdminOnly;

public sealed class ArchiveProductHandler(IProductRepository products, IUnitOfWork unitOfWork)
    : ICommandHandler<ArchiveProductCommand, Result>
{
    public async ValueTask<Result> Handle(ArchiveProductCommand command, CancellationToken cancellationToken)
    {
        var product = await products.GetByIdAsync(new ProductId(command.ProductId), cancellationToken);
        if (product is null)
            return CatalogErrors.ProductNotFound;

        product.Archive();
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
