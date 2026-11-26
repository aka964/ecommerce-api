using ECommerce.Application.Abstractions;
using ECommerce.Application.Behaviors;
using ECommerce.Domain.Catalog;
using ECommerce.Domain.Common;
using FluentValidation;
using Mediator;

namespace ECommerce.Application.Features.Catalog;

public sealed record ListCategoriesQuery : IQuery<Result<IReadOnlyList<CategoryDto>>>;

public sealed class ListCategoriesHandler(ICatalogReader reader) : IQueryHandler<ListCategoriesQuery, Result<IReadOnlyList<CategoryDto>>>
{
    public async ValueTask<Result<IReadOnlyList<CategoryDto>>> Handle(ListCategoriesQuery query, CancellationToken cancellationToken) =>
        Result<IReadOnlyList<CategoryDto>>.Success(await reader.ListCategoriesAsync(cancellationToken));
}

public sealed record CreateCategoryCommand(string Name) : ICommand<Result<Guid>>, IAdminOnly;

public sealed class CreateCategoryValidator : AbstractValidator<CreateCategoryCommand>
{
    public CreateCategoryValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
}

public sealed class CreateCategoryHandler(ICategoryRepository categories, IUnitOfWork unitOfWork)
    : ICommandHandler<CreateCategoryCommand, Result<Guid>>
{
    public async ValueTask<Result<Guid>> Handle(CreateCategoryCommand command, CancellationToken cancellationToken)
    {
        var category = Category.Create(command.Name);
        if (category.IsFailure)
            return category.Error;
        if (await categories.NameExistsAsync(category.Value.Name, except: null, cancellationToken))
            return CatalogErrors.CategoryNameTaken;

        categories.Add(category.Value);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return category.Value.Id.Value;
    }
}

public sealed record RenameCategoryCommand(Guid CategoryId, string Name) : ICommand<Result>, IAdminOnly;

public sealed class RenameCategoryValidator : AbstractValidator<RenameCategoryCommand>
{
    public RenameCategoryValidator() => RuleFor(x => x.Name).NotEmpty().MaximumLength(Category.NameMaxLength);
}

public sealed class RenameCategoryHandler(ICategoryRepository categories, IUnitOfWork unitOfWork)
    : ICommandHandler<RenameCategoryCommand, Result>
{
    public async ValueTask<Result> Handle(RenameCategoryCommand command, CancellationToken cancellationToken)
    {
        var id = new CategoryId(command.CategoryId);
        var category = await categories.GetByIdAsync(id, cancellationToken);
        if (category is null)
            return CatalogErrors.CategoryNotFound;

        var renamed = category.Rename(command.Name);
        if (renamed.IsFailure)
            return renamed;
        if (await categories.NameExistsAsync(category.Name, except: id, cancellationToken))
            return CatalogErrors.CategoryNameTaken;

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}

public sealed record DeleteCategoryCommand(Guid CategoryId) : ICommand<Result>, IAdminOnly;

public sealed class DeleteCategoryHandler(ICategoryRepository categories, IUnitOfWork unitOfWork)
    : ICommandHandler<DeleteCategoryCommand, Result>
{
    public async ValueTask<Result> Handle(DeleteCategoryCommand command, CancellationToken cancellationToken)
    {
        var id = new CategoryId(command.CategoryId);
        var category = await categories.GetByIdAsync(id, cancellationToken);
        if (category is null)
            return CatalogErrors.CategoryNotFound;
        if (await categories.HasProductsAsync(id, cancellationToken))
            return CatalogErrors.CategoryInUse;

        categories.Remove(category);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Result.Success();
    }
}
