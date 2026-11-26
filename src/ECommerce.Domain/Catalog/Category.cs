using ECommerce.Domain.Common;

namespace ECommerce.Domain.Catalog;

public sealed class Category : AggregateRoot<CategoryId>
{
    public const int NameMaxLength = 100;

    public string Name { get; private set; } = null!;

    private Category() { }

    public static Result<Category> Create(string name)
    {
        var validated = CatalogRules.ValidateName(name, NameMaxLength, CatalogErrors.CategoryNameInvalid);
        if (validated.IsFailure)
            return validated.Error;

        return new Category { Id = CategoryId.New(), Name = validated.Value };
    }

    public Result Rename(string name)
    {
        var validated = CatalogRules.ValidateName(name, NameMaxLength, CatalogErrors.CategoryNameInvalid);
        if (validated.IsFailure)
            return validated.Error;

        Name = validated.Value;
        return Result.Success();
    }
}
