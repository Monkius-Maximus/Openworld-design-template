namespace WorldSimulation.Core;

/// <summary>
/// Constantes da passagem de tempo do mundo (mesmo papel dos demais
/// *Thresholds). O ritmo real↔jogo fica na camada de engine; aqui só o que é
/// regra de simulação.
/// </summary>
public static class WorldThresholds
{
    /// <summary>Horas do dia em que o lifetime normaliza rumo ao daily (3×/dia, TS2).</summary>
    public static readonly IReadOnlyList<int> NormalizationHours = new[] { 8, 14, 20 };

    /// <summary>Hora em que um mundo novo começa (o dia 0 já está em andamento).</summary>
    public const int DefaultStartHour = 8;

    /// <summary>Caixa inicial do domicílio do jogador no mundo de demonstração.</summary>
    public const int DemoStartingFunds = 1200;

    /// <summary>Caixa inicial do domicílio vizinho no mundo de demonstração.</summary>
    public const int DemoNeighborFunds = 800;

    // ---- necessidades no mundo (D13) ----

    /// <summary>Social ganho por quem participa de uma interação aceita (os dois lados).</summary>
    public const float SocialPerAcceptedInteraction = 15f;

    /// <summary>Diversão ganha por quem toma a iniciativa de uma interação aceita.</summary>
    public const float FunPerAcceptedInteraction = 5f;

    /// <summary>Preço de uma refeição, em $Money, debitado do caixa do domicílio.</summary>
    public const int MealCost = 15;

    /// <summary>Fome recuperada por refeição.</summary>
    public const float MealHunger = 50f;

    /// <summary>Energia recuperada por descanso.</summary>
    public const float RestEnergy = 40f;

    /// <summary>Higiene recuperada por banho.</summary>
    public const float WashHygiene = 45f;
}
