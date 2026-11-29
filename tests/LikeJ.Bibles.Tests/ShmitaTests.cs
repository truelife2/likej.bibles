using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class ShmitaTests
{
    [Theory]
    [InlineData(5754)]
    [InlineData(5761)]
    [InlineData(5768)]
    [InlineData(5775)]
    [InlineData(5782)]
    [InlineData(5789)]
    [InlineData(5796)]
    public void Recognizes_known_shmita_years(int year)
    {
        Assert.True(Shmita.IsShmitaYear(year));
        Assert.Equal(7, Shmita.PositionInCycle(year));
    }

    [Theory]
    [InlineData(5783, 1)]
    [InlineData(5784, 2)]
    [InlineData(5785, 3)]
    [InlineData(5786, 4)]
    [InlineData(5787, 5)]
    [InlineData(5788, 6)]
    [InlineData(5789, 7)]
    public void Reports_position_in_cycle(int year, int position)
    {
        Assert.Equal(position, Shmita.PositionInCycle(year));
        Assert.Equal(position, HebrewYear.From(year).Position);
    }

    [Fact]
    public void Cycle_of_the_current_year_runs_from_5783_to_5789()
    {
        var cycle = ShmitaCycle.Containing(5787);

        Assert.Equal(5783, cycle.FirstYear);
        Assert.Equal(5789, cycle.LastYear);
        Assert.Equal(827, cycle.Number);
        Assert.Equal("5783–5789", cycle.Display);
        Assert.Equal(new GregorianDate(2022, 9, 26), cycle.StartsOn);
        Assert.Equal(new GregorianDate(2029, 9, 9), cycle.EndsOn);
    }

    [Fact]
    public void Cycle_table_has_seven_years_and_ends_with_the_shmita()
    {
        var cycle = ShmitaCycle.Containing(5787);

        Assert.Equal(7, cycle.Years.Count);
        Assert.Equal(new[] { 5783, 5784, 5785, 5786, 5787, 5788, 5789 }, cycle.Years.Select(year => year.Number));
        Assert.Equal(5789, cycle.ShmitaYear.Number);
        Assert.All(cycle.Years.Take(6), year => Assert.False(year.IsShmita));
        Assert.True(cycle.Years[^1].IsShmita);
        Assert.Equal("第 7 年（安息年）", cycle.Years[^1].PositionDisplay);
        Assert.Equal("第 5 年", cycle.Years[4].PositionDisplay);
    }

    [Fact]
    public void Hebrew_year_starts_on_rosh_hashanah()
    {
        var next = HebrewYear.From(5789);

        Assert.Equal(new GregorianDate(2028, 9, 21), next.StartsOn);
        Assert.Equal(new GregorianDate(2029, 9, 9), next.EndsOn);
        Assert.Equal("5789（2028–2029）", next.Display);
    }

    [Fact]
    public void Previous_shmita_year_started_in_september_2021()
    {
        var year = HebrewYear.From(5782);

        Assert.Equal(new GregorianDate(2021, 9, 7), year.StartsOn);
        Assert.Equal(new GregorianDate(2022, 9, 25), year.EndsOn);
    }

    [Fact]
    public void Consecutive_years_meet_without_a_gap()
    {
        var cycle = ShmitaCycle.Containing(5787);

        for (var i = 1; i < cycle.Years.Count; i++)
            Assert.Equal(cycle.Years[i].StartsOn, cycle.Years[i - 1].EndsOn.AddDays(1));

        var following = ShmitaCycle.Containing(5789 + 7);
        Assert.Equal(following.StartsOn, cycle.EndsOn.AddDays(1));
        Assert.Equal(5796, following.ShmitaYear.Number);
    }

    [Fact]
    public void Maps_a_gregorian_date_to_its_hebrew_year()
    {
        Assert.Equal(5787, Shmita.YearOf(new DateOnly(2026, 11, 22)));
        Assert.Equal(5789, Shmita.YearOf(new DateOnly(2028, 12, 25)));
    }

    [Fact]
    public void Anchor_year_of_the_traditional_count_is_a_shmita_year()
    {
        Assert.True(Shmita.IsShmitaYear(Shmita.EpochYear));
        Assert.Equal(0, (5789 - Shmita.EpochYear) % Shmita.CycleLength);
    }

    [Fact]
    public void Rejects_years_that_would_leave_the_supported_range()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewYear.From(Shmita.OldestYear - 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => HebrewYear.From(Shmita.NewestYear + 1));
        Assert.Throws<ArgumentOutOfRangeException>(() => ShmitaCycle.Containing(Shmita.NewestYear));
    }
}
