using ECommerce.Api.Infrastructure;
using ECommerce.Application.Features.Catalog;
using Mediator;

namespace ECommerce.Api.Endpoints;

internal static class CatalogEndpoints
{
    public sealed record NameRequest(string Name);
    public sealed record UpdateProductRequest(string Name, string? Description, Guid BrandId, Guid CategoryId);
    public sealed record PriceRequest(decimal Price, int DiscountPercent);
    public sealed record VariantRequest(string Sku, string Size, string Color, int InitialStock);
    public sealed record RestockRequest(int Quantity);
    public sealed record ImageRequest(string Url);

    public static void MapCatalogEndpoints(this IEndpointRouteBuilder app)
    {
        // Public reads
        var catalog = app.MapGroup("/api").WithTags("Catalog");
        catalog.MapGet("/brands", async (ISender sender, CancellationToken ct) => (await sender.Send(new ListBrandsQuery(), ct)).ToHttp());
        catalog.MapGet("/categories", async (ISender sender, CancellationToken ct) => (await sender.Send(new ListCategoriesQuery(), ct)).ToHttp());
        catalog.MapGet("/products", async ([AsParameters] SearchProductsQuery query, ISender sender, CancellationToken ct) =>
            (await sender.Send(query, ct)).ToHttp());
        catalog.MapGet("/products/{productId:guid}", async (Guid productId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new GetProductQuery(productId), ct)).ToHttp());

        // Admin writes
        var admin = app.MapGroup("/api/admin").WithTags("Catalog admin").RequireAuthorization(Policies.Admin);

        admin.MapPost("/brands", async (NameRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CreateBrandCommand(body.Name), ct)).ToCreated(id => $"/api/brands/{id}"));
        admin.MapPut("/brands/{brandId:guid}", async (Guid brandId, NameRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RenameBrandCommand(brandId, body.Name), ct)).ToHttp());
        admin.MapDelete("/brands/{brandId:guid}", async (Guid brandId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteBrandCommand(brandId), ct)).ToHttp());

        admin.MapPost("/categories", async (NameRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new CreateCategoryCommand(body.Name), ct)).ToCreated(id => $"/api/categories/{id}"));
        admin.MapPut("/categories/{categoryId:guid}", async (Guid categoryId, NameRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RenameCategoryCommand(categoryId, body.Name), ct)).ToHttp());
        admin.MapDelete("/categories/{categoryId:guid}", async (Guid categoryId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new DeleteCategoryCommand(categoryId), ct)).ToHttp());

        admin.MapPost("/products", async (CreateProductCommand command, ISender sender, CancellationToken ct) =>
            (await sender.Send(command, ct)).ToCreated(id => $"/api/products/{id}"));
        admin.MapPut("/products/{productId:guid}", async (Guid productId, UpdateProductRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new UpdateProductCommand(productId, body.Name, body.Description, body.BrandId, body.CategoryId), ct)).ToHttp());
        admin.MapPut("/products/{productId:guid}/price", async (Guid productId, PriceRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ChangeProductPriceCommand(productId, body.Price, body.DiscountPercent), ct)).ToHttp());
        admin.MapPost("/products/{productId:guid}/variants", async (Guid productId, VariantRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new AddVariantCommand(productId, body.Sku, body.Size, body.Color, body.InitialStock), ct))
                .ToCreated(_ => $"/api/products/{productId}"));
        admin.MapPost("/products/{productId:guid}/variants/{variantId:guid}/restock", async (Guid productId, Guid variantId, RestockRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new RestockVariantCommand(productId, variantId, body.Quantity), ct)).ToHttp());
        admin.MapPost("/products/{productId:guid}/images", async (Guid productId, ImageRequest body, ISender sender, CancellationToken ct) =>
            (await sender.Send(new AddProductImageCommand(productId, body.Url), ct)).ToHttp());
        admin.MapPost("/products/{productId:guid}/publish", async (Guid productId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new PublishProductCommand(productId), ct)).ToHttp());
        admin.MapPost("/products/{productId:guid}/archive", async (Guid productId, ISender sender, CancellationToken ct) =>
            (await sender.Send(new ArchiveProductCommand(productId), ct)).ToHttp());
    }
}
