using EconomySystem.Core;
using EconomySystem.Core.Careers;
using RelationshipSystem.Core.Interactions;
using WorldSimulation.Core;
using Xunit;

namespace WorldSimulation.Tests;

public class GameWorldTests
{
    private const float OneDay = WorldClock.MinutesPerDay;

    [Fact]
    public void Advancing_a_day_advances_market_calendar()
    {
        var world = new GameWorld();
        Assert.Equal(0, world.Market.Calendar.CurrentDay);

        world.AdvanceMinutes(OneDay);

        Assert.Equal(1, world.Market.Calendar.CurrentDay);
    }

    [Fact]
    public void Decay_and_normalization_run_on_schedule()
    {
        // começa às 8h; num dia: normaliza às 14h, 20h e 8h do dia seguinte
        // (+3 cada) e decai o daily à meia-noite (-2).
        var world = new GameWorld();
        var rel = world.Relationships.Get("a", "b");
        rel.Value.ApplyDaily(50f);

        world.AdvanceMinutes(OneDay);

        Assert.Equal(48f, rel.Value.Daily, 3);
        Assert.Equal(9f, rel.Value.Lifetime, 3);
    }

    [Fact]
    public void Talk_applies_daily_gain()
    {
        var world = DemoWorldFactory.Create();

        var outcome = world.Perform(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId, InteractionLibrary.Talk);

        Assert.True(outcome.Performed);
        Assert.True(outcome.Accepted);
        var rel = world.Relationships.Get(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId);
        Assert.Equal(3f, rel.Value.Daily, 3);
    }

    [Fact]
    public void Unavailable_interaction_returns_outcome_instead_of_throwing()
    {
        var world = DemoWorldFactory.Create();

        // Compliment exige daily >= 20; relacionamento novo está em 0.
        var outcome = world.Perform(DemoWorldFactory.PlayerId, DemoWorldFactory.BrunoId, InteractionLibrary.Compliment);

        Assert.False(outcome.Performed);
        Assert.Contains("indisponível", outcome.Message);
    }

    [Fact]
    public void Gift_debits_funds_and_applies_modifier()
    {
        var world = DemoWorldFactory.Create();
        var home = world.HouseholdOf(DemoWorldFactory.PlayerId)!;
        int before = home.Funds.Balance;

        var outcome = world.GiveGift(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId);

        Assert.True(outcome.Performed);
        Assert.True(outcome.Accepted);
        Assert.Equal(before - SocialCosts.GiftCost, home.Funds.Balance);

        var rel = world.Relationships.Get(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId);
        Assert.Contains(rel.Modifiers, m => m.Name == "Recebeu um presente");
    }

    [Fact]
    public void Gift_without_funds_cancels_without_touching_relationship()
    {
        var world = DemoWorldFactory.Create();
        var home = world.HouseholdOf(DemoWorldFactory.PlayerId)!;
        home.Funds.ForceAdjust(-home.Funds.Balance); // zera o caixa

        var outcome = world.GiveGift(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId);

        Assert.False(outcome.Performed);
        Assert.Contains("Sem dinheiro", outcome.Message);
        var rel = world.Relationships.Get(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId);
        Assert.Equal(0f, rel.Value.Daily, 3);
    }

    [Fact]
    public void Career_wage_is_paid_on_day_tick()
    {
        var world = new GameWorld();
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(500) };
        world.AddHousehold(home);
        home.Careers["w"] = new CareerState { CharacterId = "w", Career = CareerLibrary.GigCourier };

        world.AdvanceMinutes(OneDay);

        // inventário vazio → conta = 0; só o salário do nível 1 entra.
        int wage = CareerLibrary.GigCourier.LevelAt(1)!.DailyWage;
        Assert.Equal(500 + wage, home.Funds.Balance);
    }

    [Fact]
    public void Trait_wage_modifier_applies_on_world_day_tick()
    {
        var world = new GameWorld();
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(500) };
        world.AddHousehold(home);
        world.AddCharacter(new RelationshipSystem.Core.CharacterTraits
        {
            Id = "w",
            Name = "W",
            Zodiac = RelationshipSystem.Core.Zodiac.Aries,
            Aspiration = RelationshipSystem.Core.Aspiration.Wealth,
            Personality = new RelationshipSystem.Core.Personality(5, 5, 5, 5, 5),
            TurnOns = new[] { "A", "B" },
            TurnOff = "C",
            Tags = System.Array.Empty<string>(),
            Traits = new[] { RelationshipSystem.Core.PersonalityTrait.Charismatic },
        }, "casa", autonomous: false); // sem livre-arbítrio: nenhuma refeição paga no dia
        home.Careers["w"] = new CareerState { CharacterId = "w", Career = CareerLibrary.GigCourier };

        world.AdvanceMinutes(OneDay);

        // 90 × 1,05 = 94,5 → 95 (arredondamento para longe do zero).
        Assert.Equal(500 + 95, home.Funds.Balance);
    }

    // ---- Bem-estar (T2) ----

    private static RelationshipSystem.Core.CharacterTraits Person(
        string id, params RelationshipSystem.Core.PersonalityTrait[] traits) => new()
    {
        Id = id,
        Name = id,
        Zodiac = RelationshipSystem.Core.Zodiac.Aries,
        Aspiration = RelationshipSystem.Core.Aspiration.Wealth,
        Personality = new RelationshipSystem.Core.Personality(5, 5, 5, 5, 5),
        TurnOns = new[] { "A", "B" },
        TurnOff = "C",
        Tags = System.Array.Empty<string>(),
        Traits = traits,
    };

    [Fact]
    public void Workday_drain_reaches_health()
    {
        var world = new GameWorld();
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(500) };
        world.AddHousehold(home);
        world.AddCharacter(Person("w", RelationshipSystem.Core.PersonalityTrait.Workaholic), "casa");
        home.Careers["w"] = new CareerState { CharacterId = "w", Career = CareerLibrary.GigCourier };

        world.AdvanceMinutes(OneDay);

        Assert.True(world.Wellbeing.Get("w").Health < WellbeingSystem.Core.WellbeingThresholds.StartingHealth);
    }

    [Fact]
    public void Autonomous_meal_is_paid_by_the_household()
    {
        var world = new GameWorld();
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(500) };
        world.AddHousehold(home);
        world.AddCharacter(Person("p"), "casa"); // autônomo, sem emprego, sem bens

        world.AdvanceMinutes(OneDay); // a fome cruza o limiar uma vez

        Assert.Equal(500 - WorldThresholds.AutonomousMealCost, home.Funds.Balance);
    }

    [Fact]
    public void Accepted_interaction_restores_social_for_both()
    {
        var world = DemoWorldFactory.Create();
        world.AdvanceMinutes(5 * 60); // social: 90 − 5×2 = 80

        world.Perform(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId, InteractionLibrary.Talk);

        int expected = 80 + WorldThresholds.SocialPerInteraction;
        Assert.Equal(expected, world.Wellbeing.Get(DemoWorldFactory.PlayerId)[WellbeingSystem.Core.Need.Social]);
        Assert.Equal(expected, world.Wellbeing.Get(DemoWorldFactory.AliceId)[WellbeingSystem.Core.Need.Social]);
    }

    [Fact]
    public void Bad_mood_makes_the_initiator_bad_company_without_stacking()
    {
        var world = DemoWorldFactory.Create();
        world.Wellbeing.Register(DemoWorldFactory.PlayerId, autonomous: false);
        world.AdvanceMinutes(22 * 60); // necessidades do jogador desabam (humor ≈ 26)

        Assert.True(world.Wellbeing.IsInBadMood(DemoWorldFactory.PlayerId));
        world.Perform(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId, InteractionLibrary.Talk);
        Assert.True(world.Wellbeing.IsInBadMood(DemoWorldFactory.PlayerId)); // a conversa não basta (≈ 30)
        world.Perform(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId, InteractionLibrary.Talk);

        var aliceSeesPlayer = world.Relationships.Get(DemoWorldFactory.AliceId, DemoWorldFactory.PlayerId);
        Assert.Single(aliceSeesPlayer.Modifiers, m => m.Name == GameWorld.BadMoodModifierName);
    }

    [Fact]
    public void Promotion_uses_wellbeing_mood_and_trait_roll()
    {
        var world = new GameWorld(roll: () => 0.0); // rolagem sempre favorável
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(500) };
        world.AddHousehold(home);
        world.AddCharacter(Person("p", RelationshipSystem.Core.PersonalityTrait.Ambitious), "casa");
        home.Careers["p"] = new CareerState { CharacterId = "p", Career = CareerLibrary.GigCourier };
        var log = new List<string>();
        world.EventLogged += log.Add;

        // Nível 2 de Entregas exige Body 2 e humor 20. Sem treino, barrado.
        Assert.False(world.TryPromote("p").Accepted);

        // Body 2 = 60 pontos = 6 horas de prática.
        Assert.Equal(SkillSystem.Core.Skill.Body, world.NextPromotionSkill("p"));
        world.TrainForPromotion("p", hours: 6);
        Assert.Null(world.NextPromotionSkill("p"));

        var outcome = world.TryPromote("p");

        Assert.True(outcome.Accepted);
        Assert.Equal(2, home.Careers["p"].CurrentLevel);
        Assert.Contains(log, m => m.Contains("foi promovido"));
    }

    [Fact]
    public void Promotion_without_a_job_is_unavailable()
    {
        var world = DemoWorldFactory.Create();

        var outcome = world.TryPromote(DemoWorldFactory.AliceId);

        Assert.False(outcome.Performed);
        Assert.False(world.TrainForPromotion(DemoWorldFactory.AliceId).Performed);
    }

    // ---- Habilidades ----

    private static (GameWorld World, Household Home) SoloWorld()
    {
        var world = new GameWorld();
        var home = new Household { Id = "casa", Funds = new HouseholdFunds(500) };
        world.AddHousehold(home);
        world.AddCharacter(Person("p"), "casa", autonomous: false);
        return (world, home);
    }

    [Fact]
    public void Practice_takes_time_costs_energy_and_logs_level_up()
    {
        var (world, _) = SoloWorld();
        var log = new List<string>();
        world.EventLogged += log.Add;
        int hourBefore = world.Clock.HourOfDay;

        var outcome = world.Practice("p", SkillSystem.Core.Skill.Logic, hours: 2);

        Assert.True(outcome.Accepted);
        Assert.Equal(1, world.Skills.LevelOf("p", SkillSystem.Core.Skill.Logic)); // 20 pontos
        Assert.Equal(hourBefore + 2, world.Clock.HourOfDay);
        // energia: 90 − 2×(3 do relógio + 2 da prática) = 80
        Assert.Equal(80, world.Wellbeing.Get("p")[WellbeingSystem.Core.Need.Energy]);
        Assert.Contains(log, m => m.Contains("nível 1 em Lógica"));
    }

    [Fact]
    public void Bad_mood_halves_learning()
    {
        var (world, _) = SoloWorld();
        world.AdvanceMinutes(22 * 60); // humor ≈ 26
        Assert.True(world.Wellbeing.IsInBadMood("p"));

        world.Practice("p", SkillSystem.Core.Skill.Logic, hours: 1);

        Assert.Equal(5, world.Skills.Get("p").PointsIn(SkillSystem.Core.Skill.Logic));
    }

    [Fact]
    public void Freelance_requires_skill_then_trains_and_pays()
    {
        var (world, home) = SoloWorld();
        var garden = EconomySystem.Core.Economy.IncomeActivityLibrary.SellGardenProduce;

        Assert.False(world.Freelance("p", garden).Performed); // Jardinagem 0 < 1

        world.Practice("p", SkillSystem.Core.Skill.Gardening, hours: 2); // nível 1
        var outcome = world.Freelance("p", garden);

        Assert.True(outcome.Accepted); // colheita sempre vende
        Assert.Equal(500 + garden.OnSuccess.Template.Amount, home.Funds.Balance);
        Assert.Equal(40, world.Skills.Get("p").PointsIn(SkillSystem.Core.Skill.Gardening)); // 2h + 2h
    }

    [Fact]
    public void Ambitious_player_logs_workday_wellbeing_drain()
    {
        var world = DemoWorldFactory.Create();
        var log = new List<string>();
        world.EventLogged += log.Add;

        world.AdvanceMinutes(OneDay);

        Assert.Contains(log, m => m.Contains("Jogador se desgastou no trabalho"));
    }

    [Fact]
    public void Repeated_talks_form_friendship_fulfill_want_and_log_events()
    {
        var world = DemoWorldFactory.Create();
        var log = new List<string>();
        world.EventLogged += log.Add;

        for (int i = 0; i < 20; i++)
        {
            world.Perform(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId, InteractionLibrary.Talk);
            world.Perform(DemoWorldFactory.AliceId, DemoWorldFactory.PlayerId, InteractionLibrary.Talk);
        }

        Assert.True(world.Relationships.AreFriends(DemoWorldFactory.PlayerId, DemoWorldFactory.AliceId));
        Assert.True(world.WantsAndFears.MeterFor(DemoWorldFactory.PlayerId).Score > 0);
        Assert.Contains(log, m => m.Contains("amigos"));
        Assert.Contains(log, m => m.Contains("Desejo realizado"));
    }

    [Fact]
    public void Demo_world_is_fully_seeded()
    {
        var world = DemoWorldFactory.Create();

        Assert.Equal(3, world.Characters.Count);
        Assert.Equal(2, world.Households.Count);
        Assert.Equal(DemoWorldFactory.PlayerHomeId, world.HouseholdOf(DemoWorldFactory.PlayerId)!.Id);
        Assert.Equal(DemoWorldFactory.NeighborsHomeId, world.HouseholdOf(DemoWorldFactory.AliceId)!.Id);
        Assert.Equal(2, world.WantsAndFears.DesiresOf(DemoWorldFactory.PlayerId).Count);
        Assert.Equal(WorldThresholds.DemoStartingFunds,
            world.HouseholdOf(DemoWorldFactory.PlayerId)!.Funds.Balance);
    }

    [Fact]
    public void Duplicate_household_id_throws()
    {
        var world = new GameWorld();
        world.AddHousehold(new Household { Id = "casa" });
        Assert.Throws<InvalidOperationException>(() => world.AddHousehold(new Household { Id = "CASA" }));
    }

    [Fact]
    public void Character_in_unknown_household_throws()
    {
        var world = new GameWorld();
        Assert.Throws<InvalidOperationException>(() => world.AddCharacter(new RelationshipSystem.Core.CharacterTraits
        {
            Id = "x",
            Name = "X",
            Zodiac = RelationshipSystem.Core.Zodiac.Aries,
            Aspiration = RelationshipSystem.Core.Aspiration.Knowledge,
            Personality = new RelationshipSystem.Core.Personality(5, 5, 5, 5, 5),
            TurnOns = new[] { "A", "B" },
            TurnOff = "C",
            Tags = System.Array.Empty<string>(),
        }, "casa-inexistente"));
    }
}
