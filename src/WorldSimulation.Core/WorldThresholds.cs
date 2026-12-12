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

    /// <summary>Custo de uma refeição que o livre-arbítrio faz sozinho (T2).</summary>
    public const int AutonomousMealCost = 15;

    /// <summary>Necessidade Social reposta a cada interação aceita (T2).</summary>
    public const int SocialPerInteraction = 15;

    /// <summary>Diversão reposta a cada interação aceita (T2).</summary>
    public const int FunPerInteraction = 5;

    /// <summary>Energia gasta por hora de prática de uma habilidade (Body gasta mais).</summary>
    public const int PracticeEnergyPerHour = 2;
    public const int BodyPracticeEnergyPerHour = 5;

    /// <summary>Diversão gasta por hora de prática (estudar é trabalho).</summary>
    public const int PracticeFunPerHour = 2;

    /// <summary>Fator de aprendizado de quem pratica de mau humor (aprende pela metade).</summary>
    public const double BadMoodLearningFactor = 0.5;

    /// <summary>Horas de um trabalho freelance (pintar, colher, consertar…).</summary>
    public const int FreelanceHours = 2;

    /// <summary>Reputação ganha a cada promoção (T3).</summary>
    public const int PromotionReputation = 5;

    /// <summary>Reputação perdida por cada morador quando o repo-man aparece (T3).</summary>
    public const int RepoManReputation = -8;

    /// <summary>Como o outro passa a ver quem puxou conversa de mau humor (T2).</summary>
    public const float BadMoodCompanyModifier = -5f;
    public const float BadMoodCompanyHours = 12f;

}
