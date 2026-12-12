using SkillSystem.Core;
using Xunit;

namespace SkillSystem.Tests;

public class SkillTrackerTests
{
    private static (SkillTracker Tracker, CharacterSkills Alice) WithAlice()
    {
        var tracker = new SkillTracker();
        return (tracker, tracker.Register("alice"));
    }

    // ---- curva ----

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 20)]
    [InlineData(2, 60)]
    [InlineData(5, 300)]
    [InlineData(10, 1100)]
    public void Each_level_costs_more_than_the_last(int level, int points)
    {
        Assert.Equal(points, SkillThresholds.PointsForLevel(level));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(19, 0)]
    [InlineData(20, 1)]
    [InlineData(59, 1)]
    [InlineData(60, 2)]
    [InlineData(5000, 10)]
    public void Points_map_to_levels(int points, int level)
    {
        Assert.Equal(level, SkillThresholds.LevelForPoints(points));
    }

    [Fact]
    public void Level_outside_range_throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => SkillThresholds.PointsForLevel(11));
    }

    // ---- prática ----

    [Fact]
    public void New_character_starts_at_zero_in_everything()
    {
        var (_, alice) = WithAlice();

        foreach (var skill in CharacterSkills.AllSkills)
            Assert.Equal(0, alice[skill]);
    }

    [Fact]
    public void Practice_earns_points_per_hour()
    {
        var (tracker, alice) = WithAlice();

        int gained = tracker.Practice("alice", Skill.Cooking, hours: 3);

        Assert.Equal(1, gained);
        Assert.Equal(30, alice.PointsIn(Skill.Cooking));
        Assert.Equal(30, alice.PointsToNextLevel(Skill.Cooking)); // 60 − 30
    }

    [Fact]
    public void Learning_factor_scales_points()
    {
        var (tracker, alice) = WithAlice();

        tracker.Practice("alice", Skill.Logic, hours: 3, learningFactor: 0.5);

        Assert.Equal(15, alice.PointsIn(Skill.Logic));
    }

    [Fact]
    public void Big_jump_fires_one_event_per_level()
    {
        var (tracker, _) = WithAlice();
        var levels = new List<int>();
        tracker.LeveledUp += (_, _, level) => levels.Add(level);

        tracker.Practice("alice", Skill.Body, hours: 12); // 120 pontos → nível 3

        Assert.Equal(new[] { 1, 2, 3 }, levels);
    }

    [Fact]
    public void Points_cap_at_max_level()
    {
        var (tracker, alice) = WithAlice();

        tracker.Practice("alice", Skill.Charisma, hours: 1000);

        Assert.Equal(SkillThresholds.MaxLevel, alice[Skill.Charisma]);
        Assert.Equal(SkillThresholds.MaxPoints, alice.PointsIn(Skill.Charisma));
        Assert.Equal(0, alice.PointsToNextLevel(Skill.Charisma));
        Assert.Equal(0, tracker.Practice("alice", Skill.Charisma, hours: 5));
    }

    [Fact]
    public void Requirement_map_matches_career_skill_names()
    {
        var (tracker, alice) = WithAlice();
        tracker.Practice("alice", Skill.Charisma, hours: 6); // nível 2

        var map = alice.AsRequirementMap();

        Assert.Equal(2, map["Charisma"]);
        Assert.Equal(2, map["charisma"]); // sem distinção de maiúsculas
        Assert.Equal(0, map["Logic"]);
        Assert.Equal(CharacterSkills.AllSkills.Count, map.Count);
    }

    // ---- registro e validação ----

    [Fact]
    public void Register_is_idempotent()
    {
        var (tracker, alice) = WithAlice();
        tracker.Practice("alice", Skill.Cleaning, hours: 2);

        Assert.Same(alice, tracker.Register("ALICE"));
        Assert.Equal(1, tracker.Count);
        Assert.Equal(1, alice[Skill.Cleaning]);
    }

    [Fact]
    public void Unknown_character_has_level_zero()
    {
        Assert.Equal(0, new SkillTracker().LevelOf("ninguem", Skill.Logic));
    }

    [Fact]
    public void Invalid_inputs_fail_fast()
    {
        var (tracker, _) = WithAlice();

        Assert.Throws<ArgumentException>(() => tracker.Register(""));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Practice("alice", Skill.Logic, -1));
        Assert.Throws<ArgumentOutOfRangeException>(() => tracker.Practice("alice", Skill.Logic, 1, -0.1));
        Assert.Throws<KeyNotFoundException>(() => tracker.Practice("ninguem", Skill.Logic, 1));
    }
}
