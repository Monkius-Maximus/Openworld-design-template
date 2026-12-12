using EconomySystem.Core.Market;
using NeedsSystem.Core;
using RelationshipSystem.Core;
using RelationshipSystem.Core.Interactions;
using WorldSimulation.Core;
using Xunit;

namespace WorldSimulation.Tests;

public class WorldStateSerializerTests
{
    private const string Player = DemoWorldFactory.PlayerId;
    private const string Alice = DemoWorldFactory.AliceId;

    private static readonly PlacedObjectRecord[] Furniture =
    {
        new("mesa", 2, 3, 1),
        new("cadeira", -1, 4, 0),
    };

    /// <summary>Um mundo jogado: tempo, interações, compras, carreira, inflação e necessidades.</summary>
    private static GameWorld PlayedWorld()
    {
        var world = DemoWorldFactory.Create();
        world.Market.Inflation.GlobalAnnualPercent = 8m;

        world.AdvanceMinutes(WorldClock.MinutesPerDay + 150f); // dia 1, 10:30
        world.Perform(Player, Alice, InteractionLibrary.Talk);
        world.Perform(Player, Alice, InteractionLibrary.Talk);
        world.Eat(Player);

        var rel = world.Relationships.Get(Player, Alice);
        rel.AddModifier(new RelationshipModifier { Name = "Boa conversa", Value = 4f, RemainingHours = 10f });
        rel.AddSentiment(new Sentiment { Type = SentimentType.Close, Intensity = 2f, RemainingHours = 30f });
        rel.Flags.Add(RelationshipFlag.Crush);

        world.Needs.Set(Player, NeedKind.Energy, 33f);
        world.HouseholdOf(Player)!.Careers[Player].Promote();
        world.HouseholdOf(Player)!.RepoGraceDaysRemaining = 2;
        return world;
    }

    private static GameWorld RoundTrip(GameWorld original, out WorldSnapshot snapshot)
    {
        snapshot = WorldStateSerializer.Parse(WorldStateSerializer.ToJson(original, Furniture));
        var restored = DemoWorldFactory.Create(snapshot.Market);
        snapshot.ApplyTo(restored);
        return restored;
    }

    [Fact]
    public void Round_trip_restores_clock_market_and_relationships()
    {
        var original = PlayedWorld();

        var restored = RoundTrip(original, out _);

        Assert.Equal(original.Market.Calendar.CurrentDay, restored.Market.Calendar.CurrentDay);
        Assert.Equal(original.Market.Inflation.GlobalIndex, restored.Market.Inflation.GlobalIndex);
        Assert.Equal(original.Clock.MinuteOfDay, restored.Clock.MinuteOfDay, 3);

        var a = original.Relationships.Get(Player, Alice);
        var b = restored.Relationships.Get(Player, Alice);
        Assert.Equal(a.Value.Daily, b.Value.Daily, 3);
        Assert.Equal(a.Value.Lifetime, b.Value.Lifetime, 3);
        Assert.Equal(a.Romance.Daily, b.Romance.Daily, 3);
        Assert.Equal(a.AttractionScore, b.AttractionScore);
        Assert.Equal(a.Flags.OrderBy(f => f), b.Flags.OrderBy(f => f));
        Assert.Equal(a.EffectiveDaily, b.EffectiveDaily, 3);
        Assert.Contains(b.Modifiers, m => m.Name == "Boa conversa" && m.RemainingHours > 0f);
        var close = Assert.Single(b.Sentiments, s => s.Type == SentimentType.Close);
        Assert.Equal(2f, close.Intensity, 3);
    }

    [Fact]
    public void Round_trip_restores_households_careers_and_needs()
    {
        var original = PlayedWorld();

        var restored = RoundTrip(original, out _);

        var homeA = original.HouseholdOf(Player)!;
        var homeB = restored.HouseholdOf(Player)!;
        Assert.Equal(homeA.Funds.Balance, homeB.Funds.Balance);
        Assert.Equal(2, homeB.RepoGraceDaysRemaining);
        Assert.Equal(2, homeB.Careers[Player].CurrentLevel);

        foreach (var kind in NeedInfo.All)
            Assert.Equal(original.Needs.Get(Player, kind), restored.Needs.Get(Player, kind), 3);
        Assert.Equal(33f, restored.Needs.Get(Player, NeedKind.Energy), 3);
    }

    [Fact]
    public void Placed_objects_come_back_for_the_engine()
    {
        RoundTrip(PlayedWorld(), out var snapshot);

        Assert.Equal(Furniture, snapshot.PlacedObjects);
    }

    [Fact]
    public void Fulfilled_desires_stay_fulfilled_and_aspiration_is_kept()
    {
        var original = DemoWorldFactory.Create();
        original.Relationships.Get(Player, Alice).Flags.Add(RelationshipFlag.Friend);
        original.WantsAndFears.Evaluate(original.Relationships, Player); // cumpre "ficar amigo de Alice"
        Assert.DoesNotContain(original.WantsAndFears.DesiresOf(Player), d => d.Id == "want.friend.alice");

        var restored = RoundTrip(original, out _);

        // A fábrica recria o desejo; o save diz que ele já foi realizado.
        Assert.DoesNotContain(restored.WantsAndFears.DesiresOf(Player), d => d.Id == "want.friend.alice");
        Assert.Contains(restored.WantsAndFears.DesiresOf(Player), d => d.Id.StartsWith("fear.", StringComparison.Ordinal));
        Assert.Equal(
            original.WantsAndFears.MeterFor(Player).Score,
            restored.WantsAndFears.MeterFor(Player).Score);
    }

    [Fact]
    public void Continuing_after_load_matches_continuing_without_saving()
    {
        var original = PlayedWorld();
        var restored = RoundTrip(original, out _);

        original.AdvanceMinutes(WorldClock.MinutesPerDay);
        restored.AdvanceMinutes(WorldClock.MinutesPerDay);

        Assert.Equal(original.Market.Calendar.CurrentDay, restored.Market.Calendar.CurrentDay);
        Assert.Equal(original.HouseholdOf(Player)!.Funds.Balance, restored.HouseholdOf(Player)!.Funds.Balance);
        Assert.Equal(original.Needs.Get(Player, NeedKind.Hunger), restored.Needs.Get(Player, NeedKind.Hunger), 3);
        Assert.Equal(
            original.Relationships.Get(Player, Alice).Value.Lifetime,
            restored.Relationships.Get(Player, Alice).Value.Lifetime, 3);
    }

    [Fact]
    public void Unknown_ids_in_the_save_are_ignored()
    {
        var json = WorldStateSerializer.ToJson(PlayedWorld())
            .Replace("\"casa-vizinhos\"", "\"casa-que-nao-existe\"")
            .Replace("\"bruno\"", "\"fantasma\"");

        var snapshot = WorldStateSerializer.Parse(json);
        var world = DemoWorldFactory.Create(snapshot.Market);

        snapshot.ApplyTo(world); // não lança
        Assert.Equal(WorldThresholds.DemoNeighborFunds, world.HouseholdOf(Alice)!.Funds.Balance);
    }

    [Fact]
    public void Invalid_payloads_are_rejected()
    {
        var current = $"\"version\": {WorldStateSerializer.CurrentVersion}";
        var json = WorldStateSerializer.ToJson(DemoWorldFactory.Create());

        Assert.Throws<InvalidDataException>(() => WorldStateSerializer.Parse(json.Replace(current, "\"version\": 99")));
        Assert.Throws<InvalidDataException>(() => WorldStateSerializer.Parse("{\"version\": 1}"));
        Assert.Throws<ArgumentException>(() => WorldStateSerializer.Parse(" "));
    }

    [Fact]
    public void Market_history_is_attached_to_the_loaded_market()
    {
        var history = new MarketHistory();
        var snapshot = WorldStateSerializer.Parse(WorldStateSerializer.ToJson(PlayedWorld()), history);

        snapshot.Market.AdvanceDay();

        Assert.Same(history, snapshot.Market.History);
        Assert.Single(history.Samples);
    }
}
