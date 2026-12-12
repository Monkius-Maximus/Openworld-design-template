using EconomySystem.Core.Businesses;
using RelationshipSystem.Core;

namespace EconomySystem.Core.Integration;

/// <summary>
/// Costura única entre a economia e o núcleo de relacionamentos. Só LÊ o
/// <see cref="RelationshipMatrix"/> e ESCREVE de volta pelas APIs públicas já
/// existentes (<c>AddModifier</c>, <c>Value</c>) — o núcleo de relacionamentos
/// permanece intocado e livre de dependências.
/// </summary>
public sealed class RelationshipEconomyBridge
{
    private readonly RelationshipMatrix _matrix;
    private readonly Func<double> _roll;

    /// <summary>
    /// <paramref name="roll"/> é a fonte de aleatoriedade em [0, 1) das rolagens
    /// (compra do cliente, promoção por traço). O padrão é
    /// <c>Random.Shared.NextDouble</c>; testes injetam um valor fixo.
    /// </summary>
    public RelationshipEconomyBridge(RelationshipMatrix matrix, Func<double>? roll = null)
    {
        _matrix = matrix ?? throw new ArgumentNullException(nameof(matrix));
        _roll = roll ?? (() => Random.Shared.NextDouble());
    }

    /// <summary>Custo de bem-estar de cada dia de trabalho (ver <see cref="OnWorkday"/>).</summary>
    public event WellbeingDrainedHandler? WellbeingDrained;

    /// <summary>
    /// Conta quantos amigos (mútuos) um personagem tem, reusando a regra
    /// existente <see cref="RelationshipMatrix.AreFriends"/>. É o gatilho do gate
    /// de amigos das promoções (estilo The Sims 2).
    /// </summary>
    public int CountFriends(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new ArgumentException("characterId required", nameof(characterId));

        return _matrix.All
            .Where(r => r.FromId == characterId)
            .Select(r => r.ToId)
            .Distinct()
            .Count(other => _matrix.AreFriends(characterId, other));
    }

    /// <summary>
    /// Avalia uma promoção montando o <see cref="CareerContext"/> com a contagem
    /// de amigos vinda do <see cref="RelationshipMatrix"/> — é aqui que o gate
    /// social do The Sims 2 se conecta à economia. Retorna true se foi promovido.
    /// </summary>
    public bool EvaluatePromotion(CareerResolver resolver, CareerState state,
        IReadOnlyDictionary<string, int> skills, int mood)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(skills);

        var ctx = new CareerContext(skills, mood, CountFriends(state.CharacterId));
        return resolver.TryPromote(state, ctx);
    }

    /// <summary>
    /// Promoção com traços (fase T1): o gate do TS2 (habilidades + amigos + humor
    /// do próximo nível) continua obrigatório; atendido, a promoção é ROLADA com
    /// odds moduladas pelos traços do personagem. Personagem sem traços ou não
    /// registrado rola com a chance-base. <paramref name="reputation"/> (opcional, T3)
    /// soma o bônus da reputação pública às odds. Retorna true se foi promovido.
    /// </summary>
    public bool EvaluatePromotion(CareerResolver resolver, CareerState state,
        IReadOnlyDictionary<string, int> skills, int mood, CharacterRegistry characters,
        ReputationLedger? reputation = null)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(skills);
        ArgumentNullException.ThrowIfNull(characters);

        var ctx = new CareerContext(skills, mood, CountFriends(state.CharacterId));
        if (!state.EligibleForPromotion(ctx))
            return false; // gate do TS2: sem ele, não rola

        var profile = ProfileOf(state.CharacterId, characters);
        if (reputation is not null) // T3: a fama pública pesa na decisão do chefe
            profile = profile with
            {
                PromotionOddsBonus = profile.PromotionOddsBonus
                    + CareerTraitCalculator.ReputationBonus(reputation.ScoreOf(state.CharacterId)),
            };
        double odds = CareerTraitCalculator.PromotionOdds(profile);
        return _roll() < odds && resolver.TryPromote(state, ctx);
    }

    /// <summary>
    /// Efeito dos traços num dia de trabalho: emite <see cref="WellbeingDrained"/>
    /// com o custo do dia (se houver) e devolve o multiplicador de salário. Feito
    /// para o gancho <c>wageModifier</c> do <see cref="EconomyTickSystem"/>, que o
    /// chama uma vez por emprego a cada dia.
    /// </summary>
    public decimal OnWorkday(CareerState state, CharacterRegistry characters)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(characters);

        var profile = ProfileOf(state.CharacterId, characters);
        if (profile.WellbeingDrainPerDay != 0)
            WellbeingDrained?.Invoke(state.CharacterId, profile.WellbeingDrainPerDay);
        return profile.WageModifier;
    }

    private static TraitProfile ProfileOf(string characterId, CharacterRegistry characters) =>
        characters.TryGet(characterId, out var character)
            ? CareerTraitCalculator.Profile(character)
            : TraitProfile.Neutral;

    /// <summary>
    /// Probabilidade [0..1] de um cliente comprar: sobe com a simpatia
    /// (EffectiveDaily do cliente pelo dono) e cai com markup acima do padrão.
    /// Função pura — fácil de testar.
    /// </summary>
    public double PurchaseWillingness(string ownerId, string customerId, int markupPercent)
    {
        float affinity = _matrix.Get(customerId, ownerId).EffectiveDaily; // -100..100
        double fromAffinity = 0.5 + affinity / 200.0;                     // 0..1
        double markupPenalty = (markupPercent - BusinessRules.DefaultMarkupPercent) / 200.0;
        return Math.Clamp(fromAffinity - markupPenalty, 0.0, 1.0);
    }

    /// <summary>
    /// Vende ao cliente decidindo a compra a partir do relacionamento. Numa
    /// venda satisfatória, devolve um modificador "Bom atendimento" ao
    /// relacionamento cliente→dono (reusa o mecanismo de modificador do CK3).
    /// Retorna o lucro (0 se o cliente não comprou).
    /// </summary>
    public int SellViaRelationship(BusinessResolver resolver, Business business, HouseholdFunds funds, string customerId, string itemId)
    {
        ArgumentNullException.ThrowIfNull(resolver);
        ArgumentNullException.ThrowIfNull(business);

        double willingness = PurchaseWillingness(business.OwnerId, customerId, business.MarkupPercent);
        bool buys = _roll() < willingness;

        int profit = resolver.SellTo(business, funds, customerId, itemId, buys);

        if (buys)
        {
            _matrix.Get(customerId, business.OwnerId).AddModifier(new RelationshipModifier
            {
                Name = "Bom atendimento",
                Value = BusinessRules.GoodServiceModifierValue,
                RemainingHours = BusinessRules.GoodServiceModifierHours,
            });
        }

        return profit;
    }

    /// <summary>
    /// Quando o repo-man é acionado, anexa uma "memória ruim" (modificador
    /// negativo) entre os moradores do domicílio — reusando o mesmo mecanismo
    /// de modificador temporário. Não cria primitiva nova.
    /// </summary>
    public void ApplyRepoManMemory(IReadOnlyList<string> memberIds)
    {
        ArgumentNullException.ThrowIfNull(memberIds);

        foreach (var a in memberIds)
        foreach (var b in memberIds)
        {
            if (a == b) continue;
            _matrix.Get(a, b).AddModifier(new RelationshipModifier
            {
                Name = "Repo-man levou as coisas",
                Value = -10f,
                RemainingHours = 48f,
            });
        }
    }
}
