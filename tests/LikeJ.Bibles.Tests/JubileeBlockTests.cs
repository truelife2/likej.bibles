using LikeJ.Bibles.Core;

namespace LikeJ.Bibles.Tests;

public class JubileeBlockTests
{
    [Fact]
    public void Current_block_holds_seven_cycles_and_a_jubilee()
    {
        var block = JubileeBlock.Containing(5787);

        Assert.Equal(5783, block.FirstYear);
        Assert.Equal(5831, block.LastYear);
        Assert.Equal(119, block.Number);
        Assert.Equal("5783–5831", block.Display);
        Assert.Equal(7, block.Cycles.Count);
        Assert.All(block.Cycles, cycle => Assert.Equal(7, cycle.Count));
        Assert.Equal(5783, block.Cycles[0][0].Number);
        Assert.Equal(5789, block.Cycles[0][^1].Number);
        Assert.True(block.Cycles[0][^1].IsShmita);
        Assert.Equal(5831, block.Years[^1].Number);
        Assert.Equal(5832, block.JubileeYear);
        Assert.True(block.HasJubilee);
    }

    [Fact]
    public void First_block_starts_at_year_one()
    {
        var block = JubileeBlock.Containing(1);

        Assert.Equal(1, block.FirstYear);
        Assert.Equal(49, block.LastYear);
        Assert.Equal(1, block.Number);
        Assert.Equal("1–49", block.Display);
        Assert.Equal(7, block.Cycles.Count);
        Assert.Equal(50, block.JubileeYear);
        Assert.True(block.HasJubilee);
        Assert.Equal("1（西元前 3761–3760）", block.Years[0].Display);
    }

    [Fact]
    public void Last_block_is_cut_off_at_year_six_thousand()
    {
        var block = JubileeBlock.Containing(Shmita.NewestYear);

        Assert.Equal(5979, block.FirstYear);
        Assert.Equal(6000, block.LastYear);
        Assert.Equal(123, block.Number);
        Assert.Equal("5979–6000", block.Display);
        Assert.Equal(4, block.Cycles.Count);
        Assert.Equal(7, block.Cycles[^2].Count);
        Assert.Single(block.Cycles[^1]);
        Assert.Equal(6000, block.Cycles[^1][0].Number);
        Assert.False(block.HasJubilee);
    }

    [Fact]
    public void Rejects_years_outside_the_table()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => JubileeBlock.Containing(0));
        Assert.Throws<ArgumentOutOfRangeException>(() => JubileeBlock.Containing(Shmita.NewestYear + 1));
    }
}
