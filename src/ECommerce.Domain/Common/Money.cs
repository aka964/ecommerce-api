namespace ECommerce.Domain.Common;

/// <summary>An amount in one currency. Amounts are kept to the currency's minor unit (2 decimals).</summary>
public sealed record Money
{
    public const string DefaultCurrency = "USD";

    public decimal Amount { get; }
    public string Currency { get; }

    private Money(decimal amount, string currency)
    {
        Amount = decimal.Round(amount, 2, MidpointRounding.ToEven);
        Currency = currency;
    }

    public static Money Zero(string currency = DefaultCurrency) => new(0m, currency);

    public static Result<Money> Create(decimal amount, string currency = DefaultCurrency)
    {
        if (amount < 0)
            return MoneyErrors.Negative;
        if (string.IsNullOrWhiteSpace(currency) || currency.Length != 3 || !currency.All(char.IsAsciiLetterUpper))
            return MoneyErrors.InvalidCurrency;
        return new Money(amount, currency);
    }

    /// <summary>Amount in the smallest unit (cents), as payment providers expect it.</summary>
    public long MinorUnits => (long)(Amount * 100m);

    public Money Add(Money other)
    {
        EnsureSameCurrency(other);
        return new Money(Amount + other.Amount, Currency);
    }

    public Money Multiply(int quantity) => new(Amount * quantity, Currency);

    /// <summary>Applies a percentage discount, e.g. 15 means 15% off.</summary>
    public Money ApplyDiscount(int percent) => new(Amount * (100 - percent) / 100m, Currency);

    private void EnsureSameCurrency(Money other)
    {
        if (other.Currency != Currency)
            throw new InvalidOperationException($"Cannot combine {Currency} with {other.Currency}.");
    }

    public override string ToString() => $"{Amount:0.00} {Currency}";
}

public static class MoneyErrors
{
    public static readonly Error Negative = Error.Validation("Money.Negative", "An amount cannot be negative.");
    public static readonly Error InvalidCurrency = Error.Validation("Money.InvalidCurrency", "Currency must be a three-letter ISO code.");
}
