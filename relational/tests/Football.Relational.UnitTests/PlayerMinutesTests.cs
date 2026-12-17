using Football.Relational.Domain;

namespace Football.Relational.UnitTests;

public class PlayerMinutesTests
{
    private static readonly PeriodEndTime[] Ends = [new(1, 45, 2), new(2, 90, 4)];

    private static PlayerMatchSheet Sheet(bool starting = true, MatchTime? subIn = null, MatchTime? subOut = null,
        MatchTime? sentOff = null, bool inLineup = true) =>
        new(inLineup, starting, subIn, subOut, sentOff, Ends);

    [Fact]
    public void Starter_playing_whole_match_gets_full_time_with_added_minutes() =>
        Assert.Equal(96, PlayerMinutes.Calculate(Sheet()));

    [Fact]
    public void Starter_substituted_in_second_half_counts_from_zero_to_substitution() =>
        // 47 minut pierwszej połowy + 25 minut drugiej (46.–70.)
        Assert.Equal(72, PlayerMinutes.Calculate(Sheet(subOut: new MatchTime(2, 70, 0))));

    [Fact]
    public void Substitute_counts_from_entering_to_end() =>
        Assert.Equal(24, PlayerMinutes.Calculate(Sheet(starting: false, subIn: new MatchTime(2, 70, 0))));

    [Fact]
    public void Red_card_ends_appearance() =>
        Assert.Equal(30, PlayerMinutes.Calculate(Sheet(sentOff: new MatchTime(1, 30, 0))));

    [Fact]
    public void Unused_substitute_did_not_play() =>
        Assert.Null(PlayerMinutes.Calculate(Sheet(starting: false)));

    [Fact]
    public void Player_outside_lineup_did_not_play() =>
        Assert.Null(PlayerMinutes.Calculate(Sheet(inLineup: false)));

    [Fact]
    public void Substitute_entering_in_first_half_added_time() =>
        // wchodzi w 45+1, połowa kończy się 45+2, druga trwa 45+4 → 1 + 49
        Assert.Equal(50, PlayerMinutes.Calculate(Sheet(starting: false, subIn: new MatchTime(1, 45, 1))));
}
