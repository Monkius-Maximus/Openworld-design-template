using WorldSimulation.Core;
using Xunit;

namespace WorldSimulation.Tests;

public class GameModeMachineTests
{
    [Fact]
    public void Starts_exploring_with_player_and_clock_running()
    {
        var modes = new GameModeMachine();

        Assert.Equal(GameMode.Exploring, modes.Current);
        Assert.True(modes.PlayerControlEnabled);
        Assert.True(modes.ClockRunning);
        Assert.True(modes.CanAct);
        Assert.False(modes.BuildInputEnabled);
    }

    [Theory]
    [InlineData(GameMode.Dialogue)]
    [InlineData(GameMode.Market)]
    [InlineData(GameMode.Build)]
    public void Any_non_exploring_mode_stops_player_and_clock(GameMode mode)
    {
        var modes = new GameModeMachine();

        Assert.True(modes.TryEnter(mode));

        Assert.False(modes.PlayerControlEnabled);
        Assert.False(modes.ClockRunning);
        Assert.False(modes.CanAct);
        Assert.Equal(mode == GameMode.Build, modes.BuildInputEnabled);
    }

    [Fact]
    public void Build_and_market_swap_directly()
    {
        var modes = new GameModeMachine();
        modes.TryEnter(GameMode.Build);

        Assert.True(modes.TryEnter(GameMode.Market));
        Assert.Equal(GameMode.Market, modes.Current);

        Assert.True(modes.TryEnter(GameMode.Build));
        Assert.Equal(GameMode.Build, modes.Current);
    }

    [Theory]
    [InlineData(GameMode.Market)]
    [InlineData(GameMode.Build)]
    public void Dialogue_blocks_other_modes_until_closed(GameMode other)
    {
        var modes = new GameModeMachine();
        modes.TryEnter(GameMode.Dialogue);

        Assert.False(modes.TryEnter(other));
        Assert.Equal(GameMode.Dialogue, modes.Current);

        Assert.True(modes.Exit(GameMode.Dialogue));
        Assert.True(modes.TryEnter(other));
    }

    [Theory]
    [InlineData(GameMode.Market)]
    [InlineData(GameMode.Build)]
    public void Dialogue_cannot_start_from_an_overlay(GameMode overlay)
    {
        var modes = new GameModeMachine();
        modes.TryEnter(overlay);

        Assert.False(modes.TryEnter(GameMode.Dialogue));
        Assert.Equal(overlay, modes.Current);
    }

    [Fact]
    public void Toggle_enters_then_leaves()
    {
        var modes = new GameModeMachine();

        Assert.True(modes.Toggle(GameMode.Market));
        Assert.Equal(GameMode.Market, modes.Current);

        Assert.True(modes.Toggle(GameMode.Market));
        Assert.Equal(GameMode.Exploring, modes.Current);
    }

    [Fact]
    public void Exit_of_a_mode_that_is_not_current_is_ignored()
    {
        var modes = new GameModeMachine();
        modes.TryEnter(GameMode.Build);

        Assert.False(modes.Exit(GameMode.Market));
        Assert.Equal(GameMode.Build, modes.Current);
    }

    [Fact]
    public void ModeChanged_fires_only_on_real_changes()
    {
        var modes = new GameModeMachine();
        var changes = new List<(GameMode From, GameMode To)>();
        modes.ModeChanged += (from, to) => changes.Add((from, to));

        modes.TryEnter(GameMode.Build);
        modes.TryEnter(GameMode.Build);              // no-op
        modes.TryEnter(GameMode.Market);
        modes.TryEnter(GameMode.Dialogue);           // proibido
        modes.Exit(GameMode.Market);

        Assert.Equal(new[]
        {
            (GameMode.Exploring, GameMode.Build),
            (GameMode.Build, GameMode.Market),
            (GameMode.Market, GameMode.Exploring),
        }, changes);
    }
}
