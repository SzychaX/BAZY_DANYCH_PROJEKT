using Football.Relational.Domain;

namespace Football.Relational.UnitTests;

public class MatchTimeTests
{
    [Theory]
    [InlineData(1, 0, 0)]
    [InlineData(1, 45, 0)]
    [InlineData(1, 45, 3)]
    [InlineData(2, 46, 0)]
    [InlineData(2, 90, 5)]
    public void Accepts_times_allowed_by_contract(int period, int minute, int added) =>
        Assert.Null(MatchTime.Validate(period, minute, added));

    [Theory]
    [InlineData(0, 10, 0)]   // nieznana połowa
    [InlineData(1, 46, 0)]   // 46. minuta należy do drugiej połowy
    [InlineData(2, 45, 0)]   // 45. minuta należy do pierwszej połowy
    [InlineData(1, 44, 1)]   // doliczony czas tylko w 45. minucie
    [InlineData(2, 89, 2)]   // doliczony czas tylko w 90. minucie
    [InlineData(1, 30, -1)]  // ujemny doliczony czas
    [InlineData(2, 91, 0)]   // poza drugą połową
    public void Rejects_times_outside_contract(int period, int minute, int added) =>
        Assert.NotNull(MatchTime.Validate(period, minute, added));

    [Theory]
    [InlineData(1, 45, 0, true)]
    [InlineData(2, 90, 4, true)]
    [InlineData(1, 44, 0, false)]
    [InlineData(2, 89, 0, false)]
    public void Period_end_is_recorded_at_45_or_90(int period, int minute, int added, bool valid) =>
        Assert.Equal(valid, MatchTime.ValidatePeriodEnd(period, minute, added) is null);

    [Fact]
    public void Added_time_in_first_half_is_after_regular_45th_minute_but_before_46th()
    {
        var clock = new MatchClock([new PeriodEndTime(1, 45, 3)]);
        Assert.True(clock.ToAxis(new MatchTime(1, 45, 1)) > clock.ToAxis(new MatchTime(1, 45, 0)));
        Assert.True(clock.ToAxis(new MatchTime(2, 46, 0)) > clock.ToAxis(new MatchTime(1, 45, 3)));
    }

    [Fact]
    public void Second_half_starts_after_real_end_of_first_half()
    {
        var clock = new MatchClock([new PeriodEndTime(1, 45, 2), new PeriodEndTime(2, 90, 4)]);
        Assert.Equal(47, clock.FirstHalfEnd);
        Assert.Equal(48, clock.ToAxis(new MatchTime(2, 46, 0))); // minuta od początku drugiej połowy
        Assert.Equal(96, clock.MatchEnd);
    }

    [Fact]
    public void Missing_period_ends_mean_nominal_halves() =>
        Assert.Equal(90, new MatchClock([]).MatchEnd);

    [Fact]
    public void Moment_after_recorded_period_end_is_detected()
    {
        var end = new PeriodEndTime(1, 45, 2);
        Assert.True(new MatchTime(1, 45, 3).IsAfter(end));
        Assert.False(new MatchTime(1, 45, 2).IsAfter(end));
        Assert.False(new MatchTime(2, 90, 0).IsAfter(end)); // inna połowa
    }
}
