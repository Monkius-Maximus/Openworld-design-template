using WellbeingSystem.Core;
using Xunit;

namespace WellbeingSystem.Tests;

public class WellbeingTrackerTests
{
    private static (WellbeingTracker Tracker, CharacterWellbeing Alice) WithAlice(bool autonomous = false)
    {
        var tracker = new WellbeingTracker();
        return (tracker, tracker.Register("alice", autonomous));
    }

    private static void Hours(WellbeingTracker tracker, int hours)
    {
        for (int i = 0; i < hours; i++)
            tracker.HourTick();
    }

    // ---- estado inicial e humor ----

    [Fact]
    public void New_character_starts_satisfied_and_healthy()
    {
        var (_, alice) = WithAlice();

        foreach (var need in CharacterWellbeing.AllNeeds)
            Assert.Equal(WellbeingThresholds.StartingNeed, alice[need]);
        Assert.Equal(WellbeingThresholds.StartingHealth, alice.Health);
        Assert.Equal(WellbeingThresholds.StartingNeed, alice.Mood); // saúde plena não pesa
    }

    [Fact]
    public void Needs_decay_at_their_own_hourly_rate()
    {
        var (tracker, alice) = WithAlice();

        Hours(tracker, 10);

        foreach (var need in CharacterWellbeing.AllNeeds)
            Assert.Equal(WellbeingThresholds.StartingNeed - 10 * WellbeingPhysics.DecayPerHour(need), alice[need]);
    }

    [Fact]
    public void Mood_is_the_weighted_average_of_needs()
    {
        var (tracker, alice) = WithAlice();

        Hours(tracker, 10); // fome 50, energia 60, social 70, diversão 70

        // (3·50 + 3·60 + 2·70 + 2·70) / 10 = 61
        Assert.Equal(61, alice.Mood);
    }

    [Fact]
    public void Zero_health_halves_the_mood()
    {
        var (tracker, alice) = WithAlice();

        tracker.ApplyDrain("alice", 1000);

        Assert.Equal(WellbeingThresholds.Min, alice.Health);
        Assert.Equal(45, alice.Mood); // 90 × 0,5
    }

    [Fact]
    public void Unknown_character_has_neutral_mood_and_no_bad_mood()
    {
        var tracker = new WellbeingTracker();

        Assert.Equal(WellbeingTracker.UnknownMood, tracker.MoodOf("ninguem"));
        Assert.False(tracker.IsInBadMood("ninguem"));
    }

    [Fact]
    public void Neglected_needs_put_a_character_in_bad_mood()
    {
        var (tracker, _) = WithAlice();

        Hours(tracker, 22); // fome 2, energia 24, social 46, diversão 46 → humor 26

        Assert.True(tracker.IsInBadMood("alice"));
    }

    // ---- eventos e livre-arbítrio ----

    [Fact]
    public void Critical_need_fires_once_when_crossing_the_threshold()
    {
        var (tracker, _) = WithAlice();
        var critical = new List<Need>();
        tracker.NeedCritical += (_, need) => critical.Add(need);

        Hours(tracker, 30);

        // Fome cruza 15 na hora 19; energia na hora 26. Cada uma só uma vez.
        Assert.Equal(new[] { Need.Hunger, Need.Energy }, critical);
    }

    [Fact]
    public void Autonomous_character_takes_care_of_low_needs()
    {
        var (tracker, alice) = WithAlice(autonomous: true);
        var cared = new List<Need>();
        tracker.NeedAutoSatisfied += (_, need) => cared.Add(need);

        Hours(tracker, 48);

        Assert.Contains(Need.Hunger, cared);
        foreach (var need in CharacterWellbeing.AllNeeds)
            Assert.True(alice[need] >= WellbeingThresholds.AutonomyThreshold, $"{need} = {alice[need]}");
    }

    [Fact]
    public void Non_autonomous_character_is_left_alone()
    {
        var (tracker, alice) = WithAlice(autonomous: false);
        bool cared = false;
        tracker.NeedAutoSatisfied += (_, _) => cared = true;

        Hours(tracker, 48);

        Assert.False(cared);
        Assert.Equal(WellbeingThresholds.Min, alice[Need.Hunger]);
    }

    // ---- saúde ----

    [Fact]
    public void Drain_wears_health_and_negative_drain_recovers_it()
    {
        var (tracker, alice) = WithAlice();

        tracker.ApplyDrain("alice", 3);
        Assert.Equal(97, alice.Health);

        tracker.ApplyDrain("alice", -10);
        Assert.Equal(WellbeingThresholds.Max, alice.Health); // nunca passa de 100
    }

    [Fact]
    public void Drain_on_unknown_character_is_ignored()
    {
        new WellbeingTracker().ApplyDrain("ninguem", 50); // não lança
    }

    [Fact]
    public void Health_low_fires_once_when_crossing_the_threshold()
    {
        var (tracker, _) = WithAlice();
        var warnings = new List<int>();
        tracker.HealthLow += (_, health) => warnings.Add(health);

        tracker.ApplyDrain("alice", 69); // 31: ainda não
        tracker.ApplyDrain("alice", 2);  // 29: cruzou
        tracker.ApplyDrain("alice", 5);  // 24: continua baixa, sem repetir

        Assert.Equal(new[] { 29 }, warnings);
    }

    [Fact]
    public void Comfortable_day_recovers_health()
    {
        var (tracker, alice) = WithAlice();
        tracker.ApplyDrain("alice", 10);

        tracker.DailyTick(); // necessidades em 90 (média ≥ 60)

        Assert.Equal(90 + WellbeingPhysics.DailyHealthRecovery, alice.Health);
    }

    [Fact]
    public void Neglected_day_wears_health()
    {
        var (tracker, alice) = WithAlice();
        Hours(tracker, 30); // média bem abaixo de 25

        tracker.DailyTick();

        Assert.Equal(WellbeingThresholds.StartingHealth - WellbeingPhysics.DailyHealthNeglect, alice.Health);
    }

    [Fact]
    public void Middling_day_leaves_health_unchanged()
    {
        var (tracker, alice) = WithAlice();
        Hours(tracker, 15); // fome 30, energia 45, social 60, diversão 60 → média 49

        tracker.DailyTick();

        Assert.Equal(WellbeingThresholds.StartingHealth, alice.Health);
    }

    // ---- registro e validação ----

    [Fact]
    public void Register_again_keeps_state_and_updates_autonomy()
    {
        var (tracker, alice) = WithAlice(autonomous: false);
        tracker.ApplyDrain("alice", 10);

        var again = tracker.Register("ALICE", autonomous: true);

        Assert.Same(alice, again);
        Assert.Equal(90, again.Health);
        Assert.True(again.Autonomous);
        Assert.Equal(1, tracker.Count);
    }

    [Fact]
    public void Satisfy_raises_a_need_but_never_past_the_max()
    {
        var (tracker, alice) = WithAlice();
        Hours(tracker, 10); // fome 50

        alice.Satisfy(Need.Hunger, 30);
        Assert.Equal(80, alice[Need.Hunger]);

        alice.Satisfy(Need.Hunger, 500);
        Assert.Equal(WellbeingThresholds.Max, alice[Need.Hunger]);
    }

    [Fact]
    public void Invalid_inputs_fail_fast()
    {
        var (tracker, alice) = WithAlice();

        Assert.Throws<ArgumentException>(() => tracker.Register(" "));
        Assert.Throws<ArgumentOutOfRangeException>(() => alice.Satisfy(Need.Fun, -1));
        Assert.Throws<KeyNotFoundException>(() => tracker.Get("ninguem"));
    }
}
