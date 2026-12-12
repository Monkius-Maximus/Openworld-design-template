using NeedsSystem.Core;
using RelationshipSystem.Core.Interactions;
using WorldSimulation.Core;
using Xunit;

namespace WorldSimulation.Tests;

public class WorldNeedsTests
{
    private const string Player = DemoWorldFactory.PlayerId;

    [Fact]
    public void Every_character_gets_needs_tracked()
    {
        var world = DemoWorldFactory.Create();

        Assert.True(world.Needs.IsTracked(DemoWorldFactory.PlayerId));
        Assert.True(world.Needs.IsTracked(DemoWorldFactory.AliceId));
        Assert.True(world.Needs.IsTracked(DemoWorldFactory.BrunoId));
    }

    [Fact]
    public void Needs_decay_once_per_game_hour()
    {
        var world = DemoWorldFactory.Create();

        world.AdvanceMinutes(3 * 60f);

        Assert.Equal(
            NeedsThresholds.StartValue - 3 * NeedsThresholds.DecayPerHour(NeedKind.Hunger),
            world.Needs.Get(Player, NeedKind.Hunger), 3);
    }

    [Fact]
    public void Accepted_interaction_feeds_social_on_both_sides_and_fun_for_the_actor()
    {
        var world = DemoWorldFactory.Create();
        world.Needs.Set(Player, NeedKind.Social, 30f);
        world.Needs.Set(DemoWorldFactory.AliceId, NeedKind.Social, 30f);
        world.Needs.Set(Player, NeedKind.Fun, 30f);

        var outcome = world.Perform(Player, DemoWorldFactory.AliceId, InteractionLibrary.Talk);

        Assert.True(outcome.Accepted);
        Assert.Equal(30f + WorldThresholds.SocialPerAcceptedInteraction, world.Needs.Get(Player, NeedKind.Social), 3);
        Assert.Equal(30f + WorldThresholds.SocialPerAcceptedInteraction,
            world.Needs.Get(DemoWorldFactory.AliceId, NeedKind.Social), 3);
        Assert.Equal(30f + WorldThresholds.FunPerAcceptedInteraction, world.Needs.Get(Player, NeedKind.Fun), 3);
    }

    [Fact]
    public void Eating_costs_money_and_restores_hunger()
    {
        var world = DemoWorldFactory.Create();
        var funds = world.HouseholdOf(Player)!.Funds;
        int before = funds.Balance;
        world.Needs.Set(Player, NeedKind.Hunger, 10f);

        var outcome = world.Eat(Player);

        Assert.True(outcome.Performed);
        Assert.Equal(before - WorldThresholds.MealCost, funds.Balance);
        Assert.Equal(10f + WorldThresholds.MealHunger, world.Needs.Get(Player, NeedKind.Hunger), 3);
    }

    [Fact]
    public void Eating_without_money_is_an_outcome_not_an_exception()
    {
        var world = DemoWorldFactory.Create();
        var funds = world.HouseholdOf(Player)!.Funds;
        funds.ForceAdjust(-funds.Balance);
        world.Needs.Set(Player, NeedKind.Hunger, 10f);

        var outcome = world.Eat(Player);

        Assert.False(outcome.Performed);
        Assert.Equal(10f, world.Needs.Get(Player, NeedKind.Hunger));
    }

    [Fact]
    public void Rest_and_wash_restore_their_needs_for_free()
    {
        var world = DemoWorldFactory.Create();
        int before = world.HouseholdOf(Player)!.Funds.Balance;
        world.Needs.Set(Player, NeedKind.Energy, 10f);
        world.Needs.Set(Player, NeedKind.Hygiene, 10f);

        Assert.True(world.Rest(Player).Performed);
        Assert.True(world.Wash(Player).Performed);

        Assert.Equal(10f + WorldThresholds.RestEnergy, world.Needs.Get(Player, NeedKind.Energy), 3);
        Assert.Equal(10f + WorldThresholds.WashHygiene, world.Needs.Get(Player, NeedKind.Hygiene), 3);
        Assert.Equal(before, world.HouseholdOf(Player)!.Funds.Balance);
    }

    [Fact]
    public void A_need_going_critical_is_narrated_in_the_event_log()
    {
        var world = DemoWorldFactory.Create();
        var log = new List<string>();
        world.EventLogged += log.Add;
        world.Needs.Set(Player, NeedKind.Hunger, NeedsThresholds.CriticalLevel + 1f);

        world.AdvanceMinutes(60f);

        Assert.Contains(log, line => line.Contains("Fome crítica"));
    }
}
