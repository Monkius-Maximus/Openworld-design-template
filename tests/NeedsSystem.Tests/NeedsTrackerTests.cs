using NeedsSystem.Core;
using Xunit;

namespace NeedsSystem.Tests;

public class NeedsTrackerTests
{
    private static NeedsTracker Tracking(string id, float start = NeedsThresholds.StartValue)
    {
        var needs = new NeedsTracker();
        needs.Track(id, start);
        return needs;
    }

    [Fact]
    public void Tracked_character_starts_at_the_start_value_for_every_need()
    {
        var needs = Tracking("ana");

        foreach (var kind in NeedInfo.All)
            Assert.Equal(NeedsThresholds.StartValue, needs.Get("ana", kind));
        Assert.Equal(80, needs.Mood("ana"));
    }

    [Fact]
    public void Track_is_idempotent_and_does_not_reset_values()
    {
        var needs = Tracking("ana");
        needs.Set("ana", NeedKind.Hunger, 10f);

        needs.Track("ana");

        Assert.Equal(10f, needs.Get("ana", NeedKind.Hunger));
    }

    [Fact]
    public void Each_need_decays_at_its_own_hourly_rate()
    {
        var needs = Tracking("ana");

        needs.AdvanceHours(5f);

        foreach (var kind in NeedInfo.All)
            Assert.Equal(
                NeedsThresholds.StartValue - NeedsThresholds.DecayPerHour(kind) * 5f,
                needs.Get("ana", kind), 3);
    }

    [Fact]
    public void Values_are_clamped_to_the_valid_range()
    {
        var needs = Tracking("ana");

        needs.AdvanceHours(1000f);
        Assert.Equal(NeedsThresholds.Min, needs.Get("ana", NeedKind.Hunger));

        needs.Satisfy("ana", NeedKind.Hunger, 500f);
        Assert.Equal(NeedsThresholds.Max, needs.Get("ana", NeedKind.Hunger));
    }

    [Fact]
    public void Becoming_critical_fires_once_and_recovery_fires_once()
    {
        var needs = Tracking("ana", start: 25f);
        var critical = new List<NeedKind>();
        var recovered = new List<NeedKind>();
        needs.BecameCritical += (_, kind) => critical.Add(kind);
        needs.Recovered += (_, kind) => recovered.Add(kind);

        needs.AdvanceHours(2f); // Hunger 25 → 17: cruza o limiar
        needs.AdvanceHours(1f); // já crítica: não repete

        Assert.Equal(1, critical.Count(k => k == NeedKind.Hunger));
        Assert.True(needs.IsCritical("ana", NeedKind.Hunger));

        needs.Satisfy("ana", NeedKind.Hunger, 40f);

        Assert.Equal(new[] { NeedKind.Hunger }, recovered);
        Assert.False(needs.IsCritical("ana", NeedKind.Hunger));
    }

    [Fact]
    public void Set_restores_silently()
    {
        var needs = Tracking("ana");
        int events = 0;
        needs.BecameCritical += (_, _) => events++;
        needs.Recovered += (_, _) => events++;

        needs.Set("ana", NeedKind.Energy, 5f);
        needs.Set("ana", NeedKind.Energy, 90f);

        Assert.Equal(0, events);
        Assert.Equal(90f, needs.Get("ana", NeedKind.Energy));
    }

    [Fact]
    public void Mood_is_the_average_and_most_urgent_is_the_lowest()
    {
        var needs = Tracking("ana", start: 60f);
        needs.Set("ana", NeedKind.Social, 10f);

        Assert.Equal(50, needs.Mood("ana")); // (60×4 + 10) / 5
        Assert.Equal(NeedKind.Social, needs.MostUrgent("ana"));
    }

    [Fact]
    public void Untracked_character_and_negative_amounts_are_rejected()
    {
        var needs = Tracking("ana");

        Assert.Throws<KeyNotFoundException>(() => needs.Get("bia", NeedKind.Fun));
        Assert.Throws<ArgumentOutOfRangeException>(() => needs.Satisfy("ana", NeedKind.Fun, -1f));
        Assert.Throws<ArgumentOutOfRangeException>(() => needs.AdvanceHours(-1f));
        Assert.Throws<ArgumentException>(() => needs.Track(" "));
    }
}
