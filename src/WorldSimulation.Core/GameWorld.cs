using EconomySystem.Core;
using EconomySystem.Core.Integration;
using EconomySystem.Core.Market;
using EconomySystem.Core.Digital;
using EconomySystem.Core.Economy;
using RelationshipSystem.Core;
using SkillSystem.Core;
using WellbeingSystem.Core;

namespace WorldSimulation.Core;

/// <summary>
/// Fachada que amarra os núcleos num mundo jogável: relacionamentos
/// (matriz, resolver, wants &amp; fears), economia (domicílios, contas,
/// carreiras, mercado v4) e o relógio do mundo. A camada de engine só
/// conversa com esta classe: avança minutos, executa interações e escuta o
/// log de eventos — nenhum sistema conhece a engine.
/// </summary>
public sealed class GameWorld
{
    private readonly List<Household> _households = new();
    private readonly Dictionary<string, Household> _homeByMember = new(StringComparer.OrdinalIgnoreCase);
    private readonly RelationshipDecaySystem _decay = new();
    private readonly BillsSystem _bills = new();
    private readonly EconomyTickSystem _economyTick;
    private readonly PaidInteractionResolver _paid;
    private readonly RelationshipEconomyBridge _careerBridge;
    private readonly CareerResolver _careers = new();
    private readonly IncomeResolver _income = new();

    public CharacterRegistry Characters { get; } = new();
    public RelationshipMatrix Relationships { get; } = new();
    public InteractionResolver Interactions { get; }
    public WantsAndFearsSystem WantsAndFears { get; } = new();

    /// <summary>Bem-estar (T2): necessidades, saúde e humor de cada personagem.</summary>
    public WellbeingTracker Wellbeing { get; } = new();

    /// <summary>Habilidades: produtor das habilidades exigidas pelas promoções.</summary>
    public SkillTracker Skills { get; } = new();

    /// <summary>Reputação pública (T3): o que todo mundo ouviu falar de cada personagem.</summary>
    public ReputationLedger Reputation { get; } = new();

    /// <summary>Mercado v4 (dono do calendário). Injetável para reusar um save.</summary>
    public CurrencyMarket Market { get; }

    public WorldClock Clock { get; }
    public IReadOnlyList<Household> Households => _households;

    /// <summary>Narração legível dos acontecimentos (HUD/console assinam aqui).</summary>
    public event Action<string>? EventLogged;

    /// <param name="market">Mercado v4 (injetável para reusar um save).</param>
    /// <param name="startHour">Hora em que o mundo começa.</param>
    /// <param name="roll">Aleatoriedade das rolagens econômicas (promoção, compra); testes fixam.</param>
    public GameWorld(
        CurrencyMarket? market = null, int startHour = WorldThresholds.DefaultStartHour, Func<double>? roll = null)
    {
        Market = market ?? new CurrencyMarket();
        Interactions = new InteractionResolver(
            Relationships,
            (from, to, topic) => Characters.TryGet(from, out var a) && Characters.TryGet(to, out var b)
                ? InterestCalculator.ConversationModifier(a, b, topic)
                : 0f);
        WantsAndFears.AttachTo(Interactions, Relationships);
        // Traços → carreira (T1): cada dia de trabalho consulta os traços de quem
        // trabalha para modular o salário e emitir o custo de bem-estar.
        _careerBridge = new RelationshipEconomyBridge(Relationships, roll);
        _economyTick = new EconomyTickSystem(
            _bills, _careers, wageModifier: state => _careerBridge.OnWorkday(state, Characters));
        _paid = new PaidInteractionResolver(Interactions);

        Clock = new WorldClock(startHour);
        Clock.NormalizationDue += () => _decay.NormalizationTick(Relationships);
        Clock.DayElapsed += OnDayElapsed;
        Clock.HourElapsed += _ => Wellbeing.HourTick();

        WireWellbeing();
        WireReputation();
        WireEventLog();
    }

    // ---- montagem do mundo ----

    public void AddHousehold(Household household)
    {
        ArgumentNullException.ThrowIfNull(household);
        if (_households.Any(h => string.Equals(h.Id, household.Id, StringComparison.OrdinalIgnoreCase)))
            throw new InvalidOperationException($"Household '{household.Id}' already added.");
        _households.Add(household);
    }

    /// <summary>
    /// Registra um personagem e, opcionalmente, o vincula a um domicílio já
    /// adicionado (moradia é pré-requisito para interações pagas). O personagem
    /// ganha bem-estar; <paramref name="autonomous"/> liga o livre-arbítrio, que
    /// cuida sozinho das necessidades baixas (e paga a comida do domicílio).
    /// </summary>
    public void AddCharacter(CharacterTraits traits, string? householdId = null, bool autonomous = true)
    {
        ArgumentNullException.ThrowIfNull(traits);
        Characters.Add(traits);
        Wellbeing.Register(traits.Id, autonomous);
        Skills.Register(traits.Id);

        if (householdId is null)
            return;

        var home = _households.FirstOrDefault(
                h => string.Equals(h.Id, householdId, StringComparison.OrdinalIgnoreCase))
            ?? throw new InvalidOperationException($"Unknown household '{householdId}'.");
        home.MemberIds.Add(traits.Id);
        _homeByMember[traits.Id] = home;
    }

    public Household? HouseholdOf(string characterId) =>
        _homeByMember.TryGetValue(characterId ?? string.Empty, out var home) ? home : null;

    // ---- passagem de tempo ----

    /// <summary>Avança o mundo em minutos de jogo (a engine converte de delta real).</summary>
    public void AdvanceMinutes(float gameMinutes) => Clock.Advance(gameMinutes);

    private void OnDayElapsed()
    {
        // O tick v4 avança calendário + inflação e usa o próprio calendário
        // como fonte do dia da semana (salários, contas, assinaturas, folha).
        // O tick de economia emite o desgaste do trabalho (T1), que já chega à
        // saúde; só então o bem-estar fecha o dia (recuperação ou negligência).
        _economyTick.DailyTick(_households, Market);
        _decay.DailyTick(Relationships);
        Wellbeing.DailyTick();
        Reputation.DailyDecay();
        Log($"— Dia {Market.Calendar.CurrentDay} ({DayName(Market.Calendar.DayOfWeek)}) começou —");
    }

    // ---- carreira (o humor vem do bem-estar, as habilidades do SkillTracker) ----

    /// <summary>
    /// Tenta promover um personagem empregado. O gate do TS2 usa as habilidades
    /// do <see cref="Skills"/>, os amigos da matriz e o HUMOR do bem-estar;
    /// atendido, a promoção é rolada com as odds dos traços (T1).
    /// </summary>
    public InteractionOutcome TryPromote(string characterId)
    {
        var home = HouseholdOf(characterId);
        if (home is null || !home.Careers.TryGetValue(characterId, out var career))
            return InteractionOutcome.Unavailable($"{NameOf(characterId)} não tem emprego.");
        if (career.IsAtTop)
            return InteractionOutcome.Unavailable($"{NameOf(characterId)} já está no topo da carreira.");

        var skills = Skills.TryGet(characterId, out var own)
            ? own.AsRequirementMap()
            : new Dictionary<string, int>();
        int mood = Wellbeing.MoodOf(characterId);
        bool promoted = _careerBridge.EvaluatePromotion(_careers, career, skills, mood, Characters, Reputation);
        return new InteractionOutcome(true, promoted, promoted
            ? $"{NameOf(characterId)} foi promovido a {career.Title}!"
            : $"{NameOf(characterId)} não foi promovido desta vez (humor {mood}).");
    }

    /// <summary>
    /// A habilidade que mais atrasa a próxima promoção: a primeira exigida pelo
    /// próximo nível em que o personagem ainda está abaixo. Null sem emprego, no
    /// topo ou com todas as habilidades em dia.
    /// </summary>
    public Skill? NextPromotionSkill(string characterId)
    {
        var home = HouseholdOf(characterId);
        if (home is null || !home.Careers.TryGetValue(characterId, out var career))
            return null;
        var next = career.Career.LevelAt(career.CurrentLevel + 1);
        if (next is null)
            return null;

        foreach (var (name, required) in next.RequiredSkills)
        {
            if (Enum.TryParse<Skill>(name, ignoreCase: true, out var skill)
                && Skills.LevelOf(characterId, skill) < required)
                return skill;
        }
        return null;
    }

    // ---- habilidades (prática consome tempo e bem-estar) ----

    /// <summary>
    /// Pratica uma habilidade por <paramref name="hours"/> horas de jogo. Cada
    /// hora rende pontos (pela metade se estiver de mau humor), gasta energia e
    /// diversão e AVANÇA o relógio do mundo — praticar leva tempo, como no TS2.
    /// </summary>
    public InteractionOutcome Practice(string characterId, Skill skill, int hours = 1)
    {
        if (hours <= 0)
            throw new ArgumentOutOfRangeException(nameof(hours), hours, "hours must be > 0");
        if (!Skills.TryGet(characterId, out var skills))
            return InteractionOutcome.Unavailable($"{NameOf(characterId)} não pode praticar.");
        if (skills[skill] >= SkillThresholds.MaxLevel)
            return InteractionOutcome.Unavailable($"{NameOf(characterId)} já domina {SkillName(skill)}.");

        int gained = 0;
        for (int hour = 0; hour < hours; hour++)
        {
            double factor = Wellbeing.IsInBadMood(characterId) ? WorldThresholds.BadMoodLearningFactor : 1.0;
            gained += Skills.Practice(characterId, skill, 1, factor);
            Wellbeing.Consume(characterId, Need.Energy, skill == Skill.Body
                ? WorldThresholds.BodyPracticeEnergyPerHour
                : WorldThresholds.PracticeEnergyPerHour);
            Wellbeing.Consume(characterId, Need.Fun, WorldThresholds.PracticeFunPerHour);
            AdvanceMinutes(60f);
        }

        return new InteractionOutcome(true, gained > 0,
            $"{NameOf(characterId)} praticou {SkillName(skill)} por {hours}h " +
            $"(nível {skills[skill]}, faltam {skills.PointsToNextLevel(skill)} pontos).");
    }

    /// <summary>
    /// Treina a habilidade que mais atrasa a próxima promoção (ver
    /// <see cref="NextPromotionSkill"/>) por <paramref name="hours"/> horas.
    /// </summary>
    public InteractionOutcome TrainForPromotion(string characterId, int hours = 1)
    {
        var skill = NextPromotionSkill(characterId);
        return skill is { } s
            ? Practice(characterId, s, hours)
            : InteractionOutcome.Unavailable(
                $"{NameOf(characterId)} não tem habilidade a treinar para a próxima promoção.");
    }

    /// <summary>Qual habilidade cada trabalho freelance usa (e treina).</summary>
    public static IReadOnlyDictionary<string, Skill> FreelanceSkills { get; } =
        new Dictionary<string, Skill>(StringComparer.OrdinalIgnoreCase)
        {
            [IncomeActivityLibrary.SellPainting.Id] = Skill.Creativity,
            [IncomeActivityLibrary.SellGardenProduce.Id] = Skill.Gardening,
            [IncomeActivityLibrary.Craft.Id] = Skill.Mechanical,
            [DigitalIncomeLibrary.AppGig.Id] = Skill.Body,
            [DigitalIncomeLibrary.MarketplaceSale.Id] = Skill.Creativity,
        };

    /// <summary>
    /// Trabalho freelance: exige o nível mínimo da atividade, leva
    /// <see cref="WorldThresholds.FreelanceHours"/> horas (que também treinam a
    /// habilidade) e então tenta vender, com o caixa do domicílio recebendo.
    /// </summary>
    public InteractionOutcome Freelance(string characterId, IncomeActivityDefinition activity)
    {
        ArgumentNullException.ThrowIfNull(activity);

        var home = HouseholdOf(characterId);
        if (home is null)
            return InteractionOutcome.Unavailable($"{NameOf(characterId)} não pertence a um domicílio.");
        if (!FreelanceSkills.TryGetValue(activity.Id, out var skill))
            return InteractionOutcome.Unavailable($"'{activity.DisplayName}' não é um trabalho freelance conhecido.");
        if (!activity.Available(new IncomeContext(Skills.LevelOf(characterId, skill), 0.0)))
            return InteractionOutcome.Unavailable(
                $"{NameOf(characterId)} ainda não tem {SkillName(skill)} suficiente para '{activity.DisplayName}'.");

        var practice = Practice(characterId, skill, WorldThresholds.FreelanceHours);
        if (!practice.Performed)
            return practice;

        bool sold = _income.Perform(home.Id, home.Funds, activity, Skills.LevelOf(characterId, skill));
        return new InteractionOutcome(true, sold, sold
            ? $"{NameOf(characterId)} concluiu '{activity.DisplayName}' e vendeu."
            : $"{NameOf(characterId)} concluiu '{activity.DisplayName}', mas não vendeu.");
    }

    // ---- interações (a UI chama estes; indisponível vira Outcome, não exceção) ----

    public InteractionOutcome Perform(string from, string to, InteractionDefinition def, string? topic = null)
    {
        ArgumentNullException.ThrowIfNull(def);
        MeetIfStrangers(from, to);

        var rel = Relationships.Get(from, to);
        if (!def.Available(rel))
            return InteractionOutcome.Unavailable(
                $"'{def.DisplayName}' está indisponível agora ({NameOf(from)} → {NameOf(to)}).");

        bool accepted = Interactions.Perform(from, to, def, topic);
        return new InteractionOutcome(true, accepted,
            accepted ? $"{NameOf(to)} aceitou: {def.DisplayName}." : $"{NameOf(to)} recusou: {def.DisplayName}.");
    }

    /// <summary>
    /// Presente pago (integração relacionamento ↔ economia): valida domicílio
    /// e saldo ANTES de delegar, para que "sem dinheiro" seja um Outcome claro
    /// em vez do evento Cancelled do resolver.
    /// </summary>
    public InteractionOutcome GiveGift(string from, string to)
    {
        var home = HouseholdOf(from);
        if (home is null)
            return InteractionOutcome.Unavailable($"{NameOf(from)} não pertence a um domicílio.");

        var def = RelationshipSystem.Core.Interactions.InteractionLibrary.GiveGift;
        MeetIfStrangers(from, to);
        var rel = Relationships.Get(from, to);
        if (!def.Available(rel))
            return InteractionOutcome.Unavailable(
                $"'{def.DisplayName}' está indisponível agora ({NameOf(from)} → {NameOf(to)}).");

        if (home.Funds.Balance < SocialCosts.GiftCost)
            return InteractionOutcome.Unavailable(
                $"Sem dinheiro para o presente ({MarketRules.BaseCurrencySymbol}{SocialCosts.GiftCost}).");

        bool accepted = _paid.GiveGift(home.Id, home.Funds, from, to);
        return new InteractionOutcome(true, accepted,
            $"Presente entregue a {NameOf(to)} (-{MarketRules.BaseCurrencySymbol}{SocialCosts.GiftCost}).");
    }

    // ---- bem-estar (T2) ----

    /// <summary>Nome do modificador que o mau humor de quem puxa conversa deixa no outro.</summary>
    public const string BadMoodModifierName = "Estava de mau humor";

    private void WireWellbeing()
    {
        // T1 → T2: o desgaste do dia de trabalho (traços) chega à saúde.
        _careerBridge.WellbeingDrained += Wellbeing.ApplyDrain;

        // Interações sociais: quem puxa conversa de mau humor vira má companhia
        // por algumas horas (renova, não acumula); a interação aceita repõe
        // Social e Diversão dos dois lados.
        Interactions.InteractionPerformed += (from, to, def, accepted) =>
        {
            if (Wellbeing.IsInBadMood(from))
            {
                var seen = Relationships.Get(to, from);
                seen.Modifiers.RemoveAll(m => m.Name == BadMoodModifierName);
                seen.AddModifier(new RelationshipModifier
                {
                    Name = BadMoodModifierName,
                    Value = WorldThresholds.BadMoodCompanyModifier,
                    RemainingHours = WorldThresholds.BadMoodCompanyHours,
                });
            }

            if (!accepted)
                return;
            foreach (var id in new[] { from, to })
            {
                if (Wellbeing.TryGet(id, out var w))
                {
                    w.Satisfy(Need.Social, WorldThresholds.SocialPerInteraction);
                    w.Satisfy(Need.Fun, WorldThresholds.FunPerInteraction);
                }
            }
        };

        // Livre-arbítrio: a refeição sai do caixa do domicílio (TS2: a geladeira
        // custa compras). Sem dinheiro, come restos — a fome passa, o caixa não.
        Wellbeing.NeedAutoSatisfied += (id, need) =>
        {
            if (need != Need.Hunger || HouseholdOf(id) is not { } home)
                return;
            bool paid = home.Funds.TryWithdraw(new MoneyTransaction
            {
                Reason = $"Refeição de {NameOf(id)}",
                Amount = -WorldThresholds.AutonomousMealCost,
                Kind = TransactionKind.Purchase,
            });
            if (!paid)
                Log($"{NameOf(id)} comeu restos: não havia dinheiro para comida.");
        };
    }

    // ---- reputação (T3) ----

    /// <summary>Nome do modificador de primeira impressão entre estranhos.</summary>
    public const string FirstImpressionModifierName = "Primeira impressão";

    private void WireReputation()
    {
        // Quem inicia uma interação aceita ganha (ou perde) fama: elogiar e
        // presentear constroem reputação; insultar a destrói.
        Interactions.InteractionPerformed += (from, _, def, accepted) =>
        {
            if (accepted && !string.IsNullOrWhiteSpace(from))
                Reputation.Adjust(from, def.ReputationDelta, def.DisplayName);
        };

        _careers.Promoted += (characterId, level) =>
            Reputation.Adjust(characterId, WorldThresholds.PromotionReputation, $"Promoção a {level.Title}");

        _bills.RepoManDispatched += householdId =>
        {
            var home = _households.FirstOrDefault(
                h => string.Equals(h.Id, householdId, StringComparison.OrdinalIgnoreCase));
            foreach (var member in home?.MemberIds ?? new List<string>())
                Reputation.Adjust(member, WorldThresholds.RepoManReputation, "O repo-man levou bens");
        };
    }

    /// <summary>
    /// Estranhos se encontram: cada um forma uma primeira impressão do outro a
    /// partir da reputação dele — um modificador temporário que some conforme
    /// se conhecem. Só no primeiro contato (direção ainda inexistente).
    /// </summary>
    private void MeetIfStrangers(string a, string b)
    {
        Impress(observer: a, subject: b);
        Impress(observer: b, subject: a);
    }

    private void Impress(string observer, string subject)
    {
        if (string.IsNullOrWhiteSpace(observer) || string.IsNullOrWhiteSpace(subject)
            || string.Equals(observer, subject, StringComparison.OrdinalIgnoreCase)
            || Relationships.TryGet(observer, subject, out _))
            return;

        var rel = Relationships.Get(observer, subject);
        float impression = ReputationLedger.StrangerImpression(Reputation.ScoreOf(subject));
        if (impression != 0f)
        {
            rel.AddModifier(new RelationshipModifier
            {
                Name = FirstImpressionModifierName,
                Value = impression,
                RemainingHours = ReputationThresholds.StrangerImpressionHours,
            });
        }
    }

    // ---- narração ----

    private void WireEventLog()
    {
        Interactions.InteractionPerformed += (from, to, def, accepted) =>
            Log($"{NameOf(from)} → {NameOf(to)}: {def.DisplayName} ({(accepted ? "aceita" : "recusada")}).");
        Interactions.FriendshipFormed += rel =>
            Log($"{NameOf(rel.FromId)} e {NameOf(rel.ToId)} agora são amigos!");
        Interactions.FriendshipBroken += rel =>
            Log($"A amizade entre {NameOf(rel.FromId)} e {NameOf(rel.ToId)} acabou.");
        Interactions.BecameEnemies += rel =>
            Log($"{NameOf(rel.FromId)} agora considera {NameOf(rel.ToId)} um inimigo.");
        Interactions.FellInLove += rel =>
            Log($"{NameOf(rel.FromId)} se apaixonou por {NameOf(rel.ToId)}!");
        Interactions.HeartBroken += rel =>
            Log($"{NameOf(rel.FromId)} está de coração partido por {NameOf(rel.ToId)}.");

        WantsAndFears.WantFulfilled += (owner, desire) =>
            Log($"Desejo realizado — {NameOf(owner)}: {desire.Description} (+{desire.AspirationValue} aspiração).");
        WantsAndFears.FearRealized += (owner, desire) =>
            Log($"Medo concretizado — {NameOf(owner)}: {desire.Description} (-{desire.AspirationValue} aspiração).");

        _bills.BillDelivered += (householdId, amountDue, paid) =>
        {
            if (amountDue > 0)
                Log($"Conta de {MarketRules.BaseCurrencySymbol}{amountDue} em '{householdId}' " +
                    $"({(paid ? "paga" : "SEM FUNDOS")}).");
        };
        _bills.RepoManDispatched += householdId =>
            Log($"O repo-man visitou '{householdId}' e levou um bem!");

        _paid.Spent += (householdId, tx) =>
            Log($"'{householdId}' gastou {MarketRules.BaseCurrencySymbol}{-tx.Amount}: {tx.Reason}.");

        _careers.Promoted += (characterId, level) =>
            Log($"{NameOf(characterId)} foi promovido a {level.Title} " +
                $"({MarketRules.BaseCurrencySymbol}{level.DailyWage}/dia).");

        Reputation.TierChanged += (characterId, _, tier) =>
            Log($"{NameOf(characterId)} agora é {TierName(tier)} " +
                $"(reputação {Reputation.ScoreOf(characterId)}).");

        Skills.LeveledUp += (characterId, skill, level) =>
            Log($"{NameOf(characterId)} alcançou o nível {level} em {SkillName(skill)}.");
        _income.Earned += (householdId, tx) =>
            Log($"'{householdId}' recebeu {MarketRules.BaseCurrencySymbol}{tx.Amount}: {tx.Reason}.");

        Wellbeing.NeedCritical += (characterId, need) =>
            Log($"{NameOf(characterId)} está no limite: {NeedName(need)}.");
        Wellbeing.HealthLow += (characterId, health) =>
            Log($"{NameOf(characterId)} está esgotado (saúde {health}). O humor vai sofrer.");

        _careerBridge.WellbeingDrained += (characterId, amount) =>
            Log(amount > 0
                ? $"{NameOf(characterId)} se desgastou no trabalho (bem-estar -{amount})."
                : $"{NameOf(characterId)} trabalhou sem pressa (bem-estar +{-amount}).");
    }

    private void Log(string message) => EventLogged?.Invoke(message);

    private string NameOf(string id) =>
        Characters.TryGet(id, out var traits) ? traits.Name : id;

    public static string TierName(ReputationTier tier) => tier switch
    {
        ReputationTier.Infamous => "infame",
        ReputationTier.Disreputable => "mal falado",
        ReputationTier.Respected => "respeitado",
        ReputationTier.Admired => "admirado",
        _ => "desconhecido",
    };

    public static string SkillName(Skill skill) => skill switch
    {
        Skill.Cooking => "Culinária",
        Skill.Mechanical => "Mecânica",
        Skill.Charisma => "Carisma",
        Skill.Body => "Físico",
        Skill.Logic => "Lógica",
        Skill.Creativity => "Criatividade",
        Skill.Cleaning => "Limpeza",
        _ => "Jardinagem",
    };

    public static string NeedName(Need need) => need switch
    {
        Need.Hunger => "fome",
        Need.Energy => "cansaço",
        Need.Social => "solidão",
        _ => "tédio",
    };

    public static string DayName(DayOfWeek day) => day switch
    {
        DayOfWeek.Monday => "Seg",
        DayOfWeek.Tuesday => "Ter",
        DayOfWeek.Wednesday => "Qua",
        DayOfWeek.Thursday => "Qui",
        DayOfWeek.Friday => "Sex",
        DayOfWeek.Saturday => "Sáb",
        _ => "Dom",
    };
}
