using ECommerce.Domain.Common;

namespace ECommerce.Domain.Catalog;

public sealed class Brand : AggregateRoot<BrandId>
{
    public const int NameMaxLength = 100;

    public string Name { get; private set; } = null!;

    private Brand() { }

    public static Result<Brand> Create(string name)
    {
        var validated = CatalogRules.ValidateName(name, NameMaxLength, CatalogErrors.BrandNameInvalid);
        if (validated.IsFailure)
            return validated.Error;

        return new Brand { Id = BrandId.New(), Name = validated.Value };
    }

    public Result Rename(string name)
    {
        var validated = CatalogRules.ValidateName(name, NameMaxLength, CatalogErrors.BrandNameInvalid);
        if (validated.IsFailure)
            return validated.Error;

        Name = validated.Value;
        return Result.Success();
    }
}
