using System.Text.RegularExpressions;
using NexusCommerce.Domain.Common;

namespace NexusCommerce.Domain.ValueObjects;

public sealed partial record Email
{
    private const int MaxLength = 254;

    public string Value { get; }

    private Email(string value) => Value = value;

    public static Result<Email> Create(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return Result.Failure<Email>("Email cannot be empty.");

        var trimmed = value.Trim();

        if (trimmed.Length > MaxLength)
            return Result.Failure<Email>($"Email exceeds maximum length of {MaxLength} characters.");

        if (!EmailRegex().IsMatch(trimmed))
            return Result.Failure<Email>("Email format is invalid.");

        return Result.Success(new Email(trimmed.ToLowerInvariant()));
    }

    [GeneratedRegex(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.Compiled)]
    private static partial Regex EmailRegex();

    public override string ToString() => Value;
}
