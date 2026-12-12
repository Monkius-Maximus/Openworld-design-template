namespace EconomySystem.Core.Integration;

/// <summary>
/// Pesos dos traços sobre a carreira (fase T1 de <c>docs/tracos-carreira-design.md</c>).
/// Tunáveis por projeto. Espelha <c>AttractionWeights</c>: um arquivo, constantes por
/// preocupação.
/// </summary>
public static class CareerTraitWeights
{
    /// <summary>Chance-base de promoção quando o gate do TS2 é atendido.</summary>
    public const double BasePromotionChance = 0.5;

    /// <summary>Piso das odds de promoção (nunca impossível depois do gate).</summary>
    public const double MinPromotionOdds = 0.05;

    /// <summary>Teto das odds de promoção (nunca garantida).</summary>
    public const double MaxPromotionOdds = 0.95;

    // Bônus de odds de promoção (somados).
    public const double AmbitiousPromotionBonus = 0.25;
    public const double WorkaholicPromotionBonus = 0.15;
    public const double LazyPromotionBonus = -0.20;
    public const double CharismaticPromotionBonus = 0.05;

    // Multiplicadores de salário (multiplicados entre si; 1.0 = neutro).
    public const decimal CharismaticWageModifier = 1.05m;

    /// <summary>
    /// Reputação → odds de promoção (T3): cada ponto de reputação soma isto
    /// (reputação 100 → +0,20; −100 → −0,20).
    /// </summary>
    public const double ReputationPromotionFactor = 0.002;

    // Dreno de bem-estar por dia de trabalho (somados; negativo = recuperação).
    public const int AmbitiousWellbeingDrain = 1;
    public const int WorkaholicWellbeingDrain = 3;
    public const int LazyWellbeingDrain = -1;
}
