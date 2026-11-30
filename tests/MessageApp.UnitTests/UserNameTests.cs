using MessageApp.Core;

namespace MessageApp.UnitTests;

public class UserNameTests
{
    [Theory]
    [InlineData("  Ana   Maria ", "Ana Maria")]
    [InlineData("João", "João")]
    [InlineData("O'Neil-Smith_2.", "O'Neil-Smith_2.")]
    public void Parse_ValidName_ReturnsTrimmedName(string input, string expected) =>
        Assert.Equal(expected, UserName.Parse(input).Value);

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("<script>")]
    [InlineData("ana@home")]
    public void Parse_InvalidName_Throws(string? input) =>
        Assert.Throws<InvalidInputException>(() => UserName.Parse(input));

    [Theory]
    [InlineData("ANA", "ana")]
    [InlineData("João", "João")]
    public void Normalized_EquivalentNames_AreEqual(string first, string second) =>
        Assert.Equal(UserName.Parse(first).Normalized, UserName.Parse(second).Normalized);

    [Fact]
    public void Parse_LongestAllowedName_IsAccepted() =>
        Assert.Equal(UserName.MaxLength, UserName.Parse(new string('a', UserName.MaxLength)).Value.Length);

    [Fact]
    public void Parse_TooLongName_Throws() =>
        Assert.Throws<InvalidInputException>(() => UserName.Parse(new string('a', UserName.MaxLength + 1)));
}
