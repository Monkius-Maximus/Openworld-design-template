using RelationshipSystem.Core;
using RelationshipSystem.Core.Interactions;
using Xunit;

namespace RelationshipSystem.Tests;

public class ReputationLedgerTests
{
    [Fact]
    public void Unknown_character_starts_at_zero()
    {
        var ledger = new ReputationLedger();

        Assert.Equal(0, ledger.ScoreOf("alice"));
        Assert.Equal(ReputationTier.Unknown, ledger.TierOf("alice"));
    }

    [Fact]
    public void Adjust_accumulates_and_clamps()
    {
        var ledger = new ReputationLedger();

        ledger.Adjust("alice", 30, "teste");
        ledger.Adjust("ALICE", 15, "teste");
        Assert.Equal(45, ledger.ScoreOf("alice"));

        ledger.Adjust("alice", 500, "teste");
        Assert.Equal(ReputationThresholds.Max, ledger.ScoreOf("alice"));

        ledger.Adjust("alice", -1000, "teste");
        Assert.Equal(ReputationThresholds.Min, ledger.ScoreOf("alice"));
    }

    [Theory]
    [InlineData(-100, ReputationTier.Infamous)]
    [InlineData(-60, ReputationTier.Infamous)]
    [InlineData(-59, ReputationTier.Disreputable)]
    [InlineData(-20, ReputationTier.Disreputable)]
    [InlineData(-19, ReputationTier.Unknown)]
    [InlineData(19, ReputationTier.Unknown)]
    [InlineData(20, ReputationTier.Respected)]
    [InlineData(59, ReputationTier.Respected)]
    [InlineData(60, ReputationTier.Admired)]
    public void Scores_map_to_tiers(int score, ReputationTier tier)
    {
        Assert.Equal(tier, ReputationLedger.TierFor(score));
    }

    [Fact]
    public void Changed_reports_delta_and_reason()
    {
        var ledger = new ReputationLedger();
        (int Score, int Delta, string Reason)? seen = null;
        ledger.Changed += (_, score, delta, reason) => seen = (score, delta, reason);

        ledger.Adjust("alice", -4, "Insultar");

        Assert.Equal((-4, -4, "Insultar"), seen);
    }

    [Fact]
    public void Tier_change_fires_only_when_crossing()
    {
        var ledger = new ReputationLedger();
        var tiers = new List<ReputationTier>();
        ledger.TierChanged += (_, _, to) => tiers.Add(to);

        ledger.Adjust("alice", 10, "x");  // continua desconhecida
        ledger.Adjust("alice", 10, "x");  // 20: respeitada
        ledger.Adjust("alice", 5, "x");   // 25: continua respeitada

        Assert.Equal(new[] { ReputationTier.Respected }, tiers);
    }

    [Fact]
    public void Zero_delta_does_nothing()
    {
        var ledger = new ReputationLedger();
        bool fired = false;
        ledger.Changed += (_, _, _, _) => fired = true;

        ledger.Adjust("alice", 0, "nada");

        Assert.False(fired);
        Assert.Empty(ledger.All);
    }

    [Fact]
    public void Daily_decay_moves_toward_zero_from_both_sides()
    {
        var ledger = new ReputationLedger();
        ledger.Adjust("alice", 10, "x");
        ledger.Adjust("bruno", -1, "x");

        ledger.DailyDecay();

        Assert.Equal(9, ledger.ScoreOf("alice"));
        Assert.Equal(0, ledger.ScoreOf("bruno"));
        Assert.False(ledger.All.ContainsKey("bruno")); // zerado sai do livro
    }

    [Fact]
    public void Stranger_impression_is_a_fraction_of_reputation()
    {
        Assert.Equal(20f, ReputationLedger.StrangerImpression(100), 3);
        Assert.Equal(-8f, ReputationLedger.StrangerImpression(-40), 3);
        Assert.Equal(0f, ReputationLedger.StrangerImpression(0), 3);
    }

    [Fact]
    public void Invalid_inputs_fail_fast()
    {
        var ledger = new ReputationLedger();

        Assert.Throws<ArgumentException>(() => ledger.Adjust(" ", 1, "x"));
        Assert.Throws<ArgumentException>(() => ledger.Adjust("alice", 1, ""));
        Assert.Throws<ArgumentOutOfRangeException>(() => ledger.DailyDecay(-1));
    }

    [Fact]
    public void Library_interactions_carry_public_reputation()
    {
        Assert.Equal(0, InteractionLibrary.Talk.ReputationDelta);
        Assert.True(InteractionLibrary.Compliment.ReputationDelta > 0);
        Assert.True(InteractionLibrary.GiveGift.ReputationDelta > InteractionLibrary.Compliment.ReputationDelta);
        Assert.True(InteractionLibrary.Insult.ReputationDelta < 0);
    }
}
