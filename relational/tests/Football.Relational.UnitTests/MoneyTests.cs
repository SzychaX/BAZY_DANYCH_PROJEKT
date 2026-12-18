using Football.Relational.Domain;

namespace Football.Relational.UnitTests;

public class MoneyTests
{
    [Theory]
    [InlineData("0.00")]
    [InlineData("120000.00")]
    [InlineData("9999999999.99")]
    public void Parses_contract_format_and_round_trips(string text)
    {
        Assert.True(Money.TryParse(text, out var value));
        Assert.Equal(text, Money.Format(value));
    }

    [Theory]
    [InlineData("12.5")]
    [InlineData("12")]
    [InlineData("-1.00")]
    [InlineData("1,00")]
    [InlineData("12345678901.00")]
    [InlineData(" 1.00")]
    [InlineData(null)]
    public void Rejects_other_formats(string? text) => Assert.False(Money.TryParse(text, out _));

    [Fact]
    public void Formats_with_two_decimals_and_dot() => Assert.Equal("1200.50", Money.Format(1200.5m));
}
