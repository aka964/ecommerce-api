namespace ECommerce.Domain.Users;

/// <summary>An entry in a customer's address book.</summary>
public sealed class Address
{
    public AddressId Id { get; private set; }
    public string Label { get; private set; } = null!;
    public string RecipientName { get; private set; } = null!;
    public string Phone { get; private set; } = null!;
    public string Street { get; private set; } = null!;
    public string City { get; private set; } = null!;
    public string? State { get; private set; }
    public string Country { get; private set; } = null!;
    public string? PostalCode { get; private set; }

    private Address() { }

    internal static Address Create(AddressDetails details) => new Address { Id = AddressId.New() }.Apply(details);

    internal Address Apply(AddressDetails d)
    {
        Label = d.Label;
        RecipientName = d.RecipientName;
        Phone = d.Phone;
        Street = d.Street;
        City = d.City;
        State = d.State;
        Country = d.Country;
        PostalCode = d.PostalCode;
        return this;
    }
}

public sealed record AddressDetails(
    string Label,
    string RecipientName,
    string Phone,
    string Street,
    string City,
    string? State,
    string Country,
    string? PostalCode);
