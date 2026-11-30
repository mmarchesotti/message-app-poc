using System.Text;
using System.Text.RegularExpressions;

namespace MessageApp.Core;

/// <summary>A validated display name, with the form that makes it unique ignoring case and spacing.</summary>
public sealed partial record UserName
{
    public const int MaxLength = 40;

    private UserName(string value) => Value = value;

    public string Value { get; }
    public string Normalized => Value.ToUpperInvariant();

    public static UserName Parse(string? input)
    {
        var value = Whitespace().Replace(input ?? "", " ").Trim();
        if (value.Length == 0)
        {
            throw new InvalidInputException("Enter a name.");
        }

        if (value.Length > MaxLength)
        {
            throw new InvalidInputException($"Names can have at most {MaxLength} characters.");
        }

        if (!Allowed().IsMatch(value))
        {
            throw new InvalidInputException("Names can only have letters, numbers, spaces and . _ ' -");
        }

        return new UserName(value.Normalize(NormalizationForm.FormC));
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();

    [GeneratedRegex(@"^[\p{L}\p{M}\p{Nd} ._'\-]+\z")]
    private static partial Regex Allowed();
}
