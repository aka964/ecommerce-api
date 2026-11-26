using ECommerce.Domain.Common;

namespace ECommerce.Domain.Ordering;

/// <summary>
/// Copy of the delivery address taken when the order is placed. Editing the address book later
/// must not change where an existing order goes.
/// </summary>
public sealed record ShippingAddress
{
    public string RecipientName { get; }
    public string Phone { get; }
    public string Street { get; }
    public string City { get; }
    public string? State { get; }
    public string Country { get; }
    public string? PostalCode { get; }

    private ShippingAddress(string recipientName, string phone, string street, string city, string? state, string country, string? postalCode)
    {
        RecipientName = recipientName;
        Phone = phone;
        Street = street;
        City = city;
        State = state;
        Country = country;
        PostalCode = postalCode;
    }

    public static Result<ShippingAddress> Create(
        string recipientName, string phone, string street, string city, string? state, string country, string? postalCode)
    {
        static bool Valid(string? value, int max) => !string.IsNullOrWhiteSpace(value) && value.Trim().Length <= max;

        if (!Valid(recipientName, 100) || !Valid(phone, 30) || !Valid(street, 200) || !Valid(city, 100) || !Valid(country, 100))
            return OrderErrors.AddressInvalid;
        if ((state?.Length ?? 0) > 100 || (postalCode?.Length ?? 0) > 20)
            return OrderErrors.AddressInvalid;

        return new ShippingAddress(
            recipientName.Trim(), phone.Trim(), street.Trim(), city.Trim(),
            string.IsNullOrWhiteSpace(state) ? null : state.Trim(),
            country.Trim(),
            string.IsNullOrWhiteSpace(postalCode) ? null : postalCode.Trim());
    }
}
