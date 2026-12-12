using EconomySystem.Core;
using EconomySystem.Core.Careers;
using EconomySystem.Core.Integration;
using RelationshipSystem.Core;
using Xunit;

namespace EconomySystem.Tests;

/// <summary>Fase T1 de docs/tracos-carreira-design.md: traços → carreira.</summary>
public class CareerTraitTests
{
    private static CharacterTraits Character(string id, params PersonalityTrait[] traits) =>
        new()
        {
            Id = id,
            Name = id,
            Zodiac = Zodiac.Leo,
            Aspiration = Aspiration.Wealth,
            Personality = new Personality(5, 5, 5, 5, 5),
            TurnOns = new[] { "A", "B" },
            TurnOff = "C",
            Tags = Array.Empty<string>(),
            Traits = traits,
        };

    private static CharacterRegistry Registry(params CharacterTraits[] characters)
    {
        var registry = new CharacterRegistry();
        foreach (var c in characters)
            registry.Add(c);
        return registry;
    }

    // Nível 2 de Negócios exige 1 amigo, Charisma 1 e humor 30.
    private static (RelationshipMatrix Matrix, CareerState State) EligibleForLevelTwo(string id)
    {
        var matrix = new RelationshipMatrix();
        matrix.Get(id, "amigo").Value.ApplyDaily(60f);
        matrix.Get("amigo", id).Value.ApplyDaily(60f);
        return (matrix, new CareerState { CharacterId = id, Career = CareerLibrary.Business });
    }

    private static readonly Dictionary<string, int> CharismaOne = new() { ["Charisma"] = 1 };

    // ---- CareerTraitCalculator (puro) ----

    [Fact]
    public void No_traits_gives_neutral_profile()
    {
        Assert.Equal(TraitProfile.Neutral, CareerTraitCalculator.Profile(Character("a")));
    }

    [Fact]
    public void Workaholic_raises_odds_and_drains_wellbeing()
    {
        var profile = CareerTraitCalculator.Profile(Character("a", PersonalityTrait.Workaholic));

        Assert.Equal(CareerTraitWeights.WorkaholicPromotionBonus, profile.PromotionOddsBonus, 6);
        Assert.Equal(CareerTraitWeights.WorkaholicWellbeingDrain, profile.WellbeingDrainPerDay);
        Assert.True(profile.WellbeingDrainPerDay > 0);
        Assert.Equal(1m, profile.WageModifier);
    }

    [Fact]
    public void Trait_effects_combine()
    {
        var profile = CareerTraitCalculator.Profile(
            Character("a", PersonalityTrait.Ambitious, PersonalityTrait.Charismatic));

        Assert.Equal(CareerTraitWeights.AmbitiousPromotionBonus + CareerTraitWeights.CharismaticPromotionBonus,
            profile.PromotionOddsBonus, 6);
        Assert.Equal(CareerTraitWeights.CharismaticWageModifier, profile.WageModifier);
        Assert.Equal(CareerTraitWeights.AmbitiousWellbeingDrain, profile.WellbeingDrainPerDay);
    }

    [Fact]
    public void Lazy_recovers_wellbeing()
    {
        var profile = CareerTraitCalculator.Profile(Character("a", PersonalityTrait.Lazy));

        Assert.True(profile.PromotionOddsBonus < 0);
        Assert.True(profile.WellbeingDrainPerDay < 0);
    }

    [Theory]
    [InlineData(0.0, 0.5)]
    [InlineData(0.25, 0.75)]
    [InlineData(5.0, CareerTraitWeights.MaxPromotionOdds)]
    [InlineData(-5.0, CareerTraitWeights.MinPromotionOdds)]
    public void Promotion_odds_are_base_plus_bonus_clamped(double bonus, double expected)
    {
        var profile = new TraitProfile(bonus, 1m, 0);
        Assert.Equal(expected, CareerTraitCalculator.PromotionOdds(profile), 6);
    }

    // ---- Ponte: rolagem determinística ----

    [Fact]
    public void Eligible_and_low_roll_promotes()
    {
        var (matrix, state) = EligibleForLevelTwo("alice");
        var bridge = new RelationshipEconomyBridge(matrix, roll: () => 0.10);

        bool promoted = bridge.EvaluatePromotion(new CareerResolver(), state, CharismaOne, mood: 40,
            Registry(Character("alice", PersonalityTrait.Ambitious)));

        Assert.True(promoted);
        Assert.Equal(2, state.CurrentLevel);
    }

    [Fact]
    public void Eligible_but_roll_above_odds_does_not_promote()
    {
        var (matrix, state) = EligibleForLevelTwo("alice");
        var bridge = new RelationshipEconomyBridge(matrix, roll: () => 0.99);

        bool promoted = bridge.EvaluatePromotion(new CareerResolver(), state, CharismaOne, mood: 40,
            Registry(Character("alice", PersonalityTrait.Ambitious)));

        Assert.False(promoted);
        Assert.Equal(1, state.CurrentLevel);
    }

    [Fact]
    public void Trait_decides_a_borderline_roll()
    {
        // roll 0.60: acima da base (0.50), abaixo de base + Ambitious (0.75).
        var (m1, ambitious) = EligibleForLevelTwo("alice");
        var (m2, lazy) = EligibleForLevelTwo("alice");

        new RelationshipEconomyBridge(m1, roll: () => 0.60).EvaluatePromotion(new CareerResolver(),
            ambitious, CharismaOne, 40, Registry(Character("alice", PersonalityTrait.Ambitious)));
        new RelationshipEconomyBridge(m2, roll: () => 0.60).EvaluatePromotion(new CareerResolver(),
            lazy, CharismaOne, 40, Registry(Character("alice", PersonalityTrait.Lazy)));

        Assert.Equal(2, ambitious.CurrentLevel);
        Assert.Equal(1, lazy.CurrentLevel);
    }

    [Fact]
    public void Not_eligible_never_rolls()
    {
        var matrix = new RelationshipMatrix(); // sem amigos: falha o gate do TS2
        int rolls = 0;
        var bridge = new RelationshipEconomyBridge(matrix, roll: () => { rolls++; return 0.0; });
        var state = new CareerState { CharacterId = "alice", Career = CareerLibrary.Business };

        bool promoted = bridge.EvaluatePromotion(new CareerResolver(), state, CharismaOne, mood: 40,
            Registry(Character("alice", PersonalityTrait.Workaholic)));

        Assert.False(promoted);
        Assert.Equal(0, rolls);
    }

    [Fact]
    public void Unregistered_character_rolls_with_base_chance()
    {
        var (matrix, state) = EligibleForLevelTwo("alice");
        var bridge = new RelationshipEconomyBridge(matrix, roll: () => 0.49);

        bool promoted = bridge.EvaluatePromotion(new CareerResolver(), state, CharismaOne, mood: 40,
            new CharacterRegistry());

        Assert.True(promoted); // 0.49 < 0.50
    }

    [Fact]
    public void Reputation_tips_a_borderline_roll()
    {
        // roll 0.55, sem traços: base 0.50 barra; reputação +50 → 0.60 promove.
        var (m1, famous) = EligibleForLevelTwo("alice");
        var (m2, notorious) = EligibleForLevelTwo("alice");
        var good = new ReputationLedger();
        good.Adjust("alice", 50, "fama");
        var bad = new ReputationLedger();
        bad.Adjust("alice", -50, "escândalo");

        new RelationshipEconomyBridge(m1, roll: () => 0.55).EvaluatePromotion(new CareerResolver(),
            famous, CharismaOne, 40, Registry(Character("alice")), good);
        new RelationshipEconomyBridge(m2, roll: () => 0.55).EvaluatePromotion(new CareerResolver(),
            notorious, CharismaOne, 40, Registry(Character("alice")), bad);

        Assert.Equal(2, famous.CurrentLevel);
        Assert.Equal(1, notorious.CurrentLevel);
    }

    [Theory]
    [InlineData(100, 0.2)]
    [InlineData(-100, -0.2)]
    [InlineData(0, 0.0)]
    public void Reputation_bonus_is_linear(int reputation, double bonus)
    {
        Assert.Equal(bonus, CareerTraitCalculator.ReputationBonus(reputation), 6);
    }

    [Fact]
    public void Old_overload_stays_a_pure_gate()
    {
        var (matrix, state) = EligibleForLevelTwo("alice");
        var bridge = new RelationshipEconomyBridge(matrix, roll: () => 0.99); // nunca usado

        Assert.True(bridge.EvaluatePromotion(new CareerResolver(), state, CharismaOne, mood: 40));
    }

    // ---- Dia de trabalho: salário modulado + dreno ----

    [Fact]
    public void OnWorkday_emits_drain_and_returns_wage_modifier()
    {
        var bridge = new RelationshipEconomyBridge(new RelationshipMatrix());
        var registry = Registry(Character("alice", PersonalityTrait.Workaholic, PersonalityTrait.Charismatic));
        (string Id, int Amount)? drained = null;
        bridge.WellbeingDrained += (id, amount) => drained = (id, amount);

        decimal modifier = bridge.OnWorkday(
            new CareerState { CharacterId = "alice", Career = CareerLibrary.Business }, registry);

        Assert.Equal(CareerTraitWeights.CharismaticWageModifier, modifier);
        Assert.Equal(("alice", CareerTraitWeights.WorkaholicWellbeingDrain), drained);
    }

    [Fact]
    public void OnWorkday_without_traits_is_silent_and_neutral()
    {
        var bridge = new RelationshipEconomyBridge(new RelationshipMatrix());
        bool fired = false;
        bridge.WellbeingDrained += (_, _) => fired = true;

        decimal modifier = bridge.OnWorkday(
            new CareerState { CharacterId = "alice", Career = CareerLibrary.Business },
            Registry(Character("alice")));

        Assert.Equal(1m, modifier);
        Assert.False(fired);
    }

    [Fact]
    public void Tick_applies_trait_wage_modifier()
    {
        var bridge = new RelationshipEconomyBridge(new RelationshipMatrix());
        var registry = Registry(Character("alice", PersonalityTrait.Charismatic));
        var tick = new EconomyTickSystem(new BillsSystem(),
            wageModifier: state => bridge.OnWorkday(state, registry));
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(0) };
        home.Careers["alice"] = new CareerState { CharacterId = "alice", Career = CareerLibrary.Business };

        tick.DailyTick(home, DayOfWeek.Monday); // segunda: sem conta

        // 140 × 1,05 = 147
        Assert.Equal(147, home.Funds.Balance);
    }

    [Fact]
    public void Tick_without_hook_pays_classic_wage()
    {
        var tick = new EconomyTickSystem(new BillsSystem());
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(0) };
        home.Careers["alice"] = new CareerState { CharacterId = "alice", Career = CareerLibrary.Business };

        tick.DailyTick(home, DayOfWeek.Monday);

        Assert.Equal(140, home.Funds.Balance);
    }
}
