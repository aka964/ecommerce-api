namespace ECommerce.Domain.Users;

public readonly record struct UserId(Guid Value)
{
    public static UserId New() => new(Guid.CreateVersion7());
}

public readonly record struct AddressId(Guid Value)
{
    public static AddressId New() => new(Guid.CreateVersion7());
}
