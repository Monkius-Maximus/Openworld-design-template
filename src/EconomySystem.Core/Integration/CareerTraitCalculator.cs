using RelationshipSystem.Core;

namespace EconomySystem.Core.Integration;

/// <summary>
/// Resumo dos efeitos dos traços de um personagem sobre a carreira, para a ponte
/// não reimplementar regras. <see cref="Neutral"/> é o perfil de quem não tem
/// traços: não muda salário nem bem-estar.
/// </summary>
/// <param name="PromotionOddsBonus">Somado à chance-base de promoção.</param>
/// <param name="WageModifier">Multiplicador de salário (1 = neutro).</param>
/// <param name="WellbeingDrainPerDay">Custo de bem-estar por dia de trabalho (negativo = recupera).</param>
public readonly record struct TraitProfile(
    double PromotionOddsBonus,
    decimal WageModifier,
    int WellbeingDrainPerDay)
{
    /// <summary>Perfil sem efeitos (personagem sem traços ou não registrado).</summary>
    public static TraitProfile Neutral { get; } = new(0.0, 1m, 0);
}

/// <summary>
/// Traços → efeitos de carreira. Função pura e sem estado, como o
/// <c>AttractionCalculator</c>.
/// </summary>
public static class CareerTraitCalculator
{
    /// <summary>
    /// Condensa os traços discretos do personagem: bônus de odds e drenos somam,
    /// multiplicadores de salário se multiplicam.
    /// </summary>
    public static TraitProfile Profile(CharacterTraits character)
    {
        ArgumentNullException.ThrowIfNull(character);

        double odds = 0.0;
        decimal wage = 1m;
        int drain = 0;

        foreach (var trait in character.Traits)
        {
            switch (trait)
            {
                case PersonalityTrait.Ambitious:
                    odds += CareerTraitWeights.AmbitiousPromotionBonus;
                    drain += CareerTraitWeights.AmbitiousWellbeingDrain;
                    break;
                case PersonalityTrait.Workaholic:
                    odds += CareerTraitWeights.WorkaholicPromotionBonus;
                    drain += CareerTraitWeights.WorkaholicWellbeingDrain;
                    break;
                case PersonalityTrait.Lazy:
                    odds += CareerTraitWeights.LazyPromotionBonus;
                    drain += CareerTraitWeights.LazyWellbeingDrain;
                    break;
                case PersonalityTrait.Charismatic:
                    odds += CareerTraitWeights.CharismaticPromotionBonus;
                    wage *= CareerTraitWeights.CharismaticWageModifier;
                    break;
            }
        }

        return new TraitProfile(odds, wage, drain);
    }

    /// <summary>Bônus de odds de promoção pela reputação pública (T3).</summary>
    public static double ReputationBonus(int reputation) =>
        reputation * CareerTraitWeights.ReputationPromotionFactor;

    /// <summary>
    /// Odds de promoção depois do gate:
    /// <c>clamp(base + bônus, MinPromotionOdds, MaxPromotionOdds)</c>.
    /// </summary>
    public static double PromotionOdds(
        TraitProfile profile, double baseChance = CareerTraitWeights.BasePromotionChance) =>
        Math.Clamp(baseChance + profile.PromotionOddsBonus,
            CareerTraitWeights.MinPromotionOdds, CareerTraitWeights.MaxPromotionOdds);
}
