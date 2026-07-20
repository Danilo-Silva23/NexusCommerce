using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed record Address
{
    private static readonly HashSet<string> ValidStates = new(StringComparer.OrdinalIgnoreCase)
    {
        "AC", "AL", "AP", "AM", "BA", "CE", "DF", "ES", "GO", "MA", "MT", "MS", "MG",
        "PA", "PB", "PR", "PE", "PI", "RJ", "RN", "RS", "RO", "RR", "SC", "SP", "SE", "TO"
    };

    public string Street { get; }
    public string Number { get; }
    public string Neighborhood { get; }
    public string City { get; }
    public string State { get; }
    public string ZipCode { get; }

    private Address(string street, string number, string neighborhood, string city, string state, string zipCode)
    {
        Street = street;
        Number = number;
        Neighborhood = neighborhood;
        City = city;
        State = state;
        ZipCode = zipCode;
    }

    public static Result<Address> Create(
        string street,
        string number,
        string neighborhood,
        string city,
        string state,
        string zipCode)
    {
        if (string.IsNullOrWhiteSpace(street) || street.Trim().Length is < 3 or > 100)
            return Result.Failure<Address>("Street must be between 3 and 100 characters.");

        if (string.IsNullOrWhiteSpace(number) || number.Trim().Length is < 1 or > 10)
            return Result.Failure<Address>("Number must be between 1 and 10 characters.");

        if (string.IsNullOrWhiteSpace(neighborhood) || neighborhood.Trim().Length is < 2 or > 100)
            return Result.Failure<Address>("Neighborhood must be between 2 and 100 characters.");

        if (string.IsNullOrWhiteSpace(city) || city.Trim().Length is < 2 or > 100)
            return Result.Failure<Address>("City must be between 2 and 100 characters.");

        if (string.IsNullOrWhiteSpace(state))
            return Result.Failure<Address>("State is required.");

        var normalizedState = state.Trim().ToUpperInvariant();
        if (normalizedState.Length != 2)
            return Result.Failure<Address>("State must be a 2-letter Brazilian UF code.");

        if (!ValidStates.Contains(normalizedState))
            return Result.Failure<Address>($"'{normalizedState}' is not a valid Brazilian UF code.");

        if (string.IsNullOrWhiteSpace(zipCode))
            return Result.Failure<Address>("ZipCode is required.");

        var normalizedZipCode = zipCode.Replace("-", string.Empty).Trim();
        if (normalizedZipCode.Length != 8 || !normalizedZipCode.All(char.IsDigit))
            return Result.Failure<Address>("ZipCode must contain exactly 8 digits.");

        return Result.Success(new Address(
            street.Trim(),
            number.Trim(),
            neighborhood.Trim(),
            city.Trim(),
            normalizedState,
            normalizedZipCode));
    }

    public override string ToString() => $"{Street}, {Number} - {Neighborhood}, {City}/{State} - CEP {ZipCode}";
}
