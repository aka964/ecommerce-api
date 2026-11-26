using ECommerce.Application.Abstractions;
using ECommerce.Application.Behaviors;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Catalog;

public sealed record ListBrandsQuery : IQuery<Result<IReadOnlyList<BrandDto>>>;

public sealed class ListBrandsHandler(ICatalogReader reader) : IQueryHandler<ListBrandsQuery, Result<IReadOnlyList<BrandDto>>>
{
    public async ValueTask<Result<IReadOnlyList<BrandDto>>> Handle(ListBrandsQuery query, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<BrandDto>>.Success(await reader.ListBrandsAsync(cancellationToken));
}

public sealed record CreateBrandCommand(string Name) : ICommand<Result<Guid>>, IAdminOnly;

public sealed class CreateBrandValidator : AbstractValidator<CreateBrandCommand>
{
    public CreateBrandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(Brand.NameMaxLength);
}

public sealed class CreateBrandHandler(IBrandRepository brands, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateBrandCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(CreateBrandCommand command, CancellationToken cancellationToken)
    {
        var brand = Brand.Create(command.Name);
        if (brand.IsFailure)
            return brand.Error;
        if (await brands.NameExistsAsync(brand.Value.Name, except: null, cancellationToken))
            return CatalogErrors.BrandNameTaken;

        brands.Add(brand.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return brand.Value.Id.Value;
    }
}

public sealed record RenameBrandCommand(Guid BrandId, string Name) : ICommand<Result>, IAdminOnly;

public sealed class RenameBrandValidator : AbstractValidator<RenameBrandCommand>
{
    public RenameBrandValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(Brand.NameMaxLength);
}

public sealed class RenameBrandHandler(IBrandRepository brands, IUnitOfWork unitOfWork)
    : ICommandHandler<RenameBrandCommand, Result>
{
    public async ValueTask<Result> Handle(RenameBrandCommand command, CancellationToken cancellationToken)
    {
        var id = new BrandId(command.BrandId);
        var brand = await brands.GetByIdAsync(id, cancellationToken);
        if (brand is null)
            return CatalogErrors.BrandNotFound;

        var renamed = brand.Rename(command.Name);
        if (renamed.IsFailure)
            return renamed;
        if (await brands.NameExistsAsync(brand.Name, except: id, cancellationToken))
            return CatalogErrors.BrandNameTaken;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record DeleteBrandCommand(Guid BrandId) : ICommand<Result>, IAdminOnly;

public sealed class DeleteBrandHandler(IBrandRepository brands, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteBrandCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteBrandCommand command, CancellationToken cancellationToken)
    {
        var id = new BrandId(command.BrandId);
        var brand = await brands.GetByIdAsync(id, cancellationToken);
        if (brand is null)
            return CatalogErrors.BrandNotFound;
        if (await brands.HasProductsAsync(id, cancellationToken))
            return CatalogErrors.BrandInUse;

        brands.Remove(brand);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
