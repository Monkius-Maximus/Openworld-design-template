namespace WellbeingSystem.Core;

/// <summary>
/// Limiares do bem-estar (fase T2 de <c>docs/tracos-carreira-design.md</c>). Tunáveis
/// por projeto; mesmo papel dos demais <c>*Thresholds</c>. Necessidades, saúde e
/// humor vivem em [0, 100]; 100 = plenamente satisfeito.
/// </summary>
public static class WellbeingThresholds
{
    public const int Min = 0;
    public const int Max = 100;

    /// <summary>Valor inicial de cada necessidade de um personagem novo.</summary>
    public const int StartingNeed = 90;

    /// <summary>Saúde inicial (física e mental) de um personagem novo.</summary>
    public const int StartingHealth = 100;

    /// <summary>Abaixo disto a necessidade é crítica (evento <c>NeedCritical</c>).</summary>
    public const int CriticalNeed = 15;

    /// <summary>
    /// Livre-arbítrio (TS2): um personagem autônomo cuida sozinho da necessidade
    /// que cair abaixo deste valor.
    /// </summary>
    public const int AutonomyThreshold = 30;

    /// <summary>Quanto o livre-arbítrio repõe de uma vez.</summary>
    public const int AutonomyRestore = 60;

    /// <summary>Humor abaixo disto é mau humor: o personagem é má companhia.</summary>
    public const int BadMood = 35;

    /// <summary>Saúde abaixo disto é esgotamento (evento <c>HealthLow</c>).</summary>
    public const int LowHealth = 30;

    /// <summary>Média das necessidades ≥ isto ao fim do dia recupera saúde.</summary>
    public const int ComfortableAverage = 60;

    /// <summary>Média das necessidades &lt; isto ao fim do dia desgasta saúde.</summary>
    public const int NeglectedAverage = 25;
}

/// <summary>Ritmos do bem-estar, por hora e por dia de jogo.</summary>
public static class WellbeingPhysics
{
    /// <summary>Queda por hora de jogo de cada necessidade.</summary>
    public static int DecayPerHour(Need need) => need switch
    {
        Need.Hunger => 4,
        Need.Energy => 3,
        Need.Social => 2,
        Need.Fun => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(need), need, "Unknown need"),
    };

    /// <summary>Peso da necessidade no humor (fome e energia pesam mais, como no TS2).</summary>
    public static int MoodWeight(Need need) => need switch
    {
        Need.Hunger => 3,
        Need.Energy => 3,
        Need.Social => 2,
        Need.Fun => 2,
        _ => throw new ArgumentOutOfRangeException(nameof(need), need, "Unknown need"),
    };

    /// <summary>Saúde recuperada num dia confortável.</summary>
    public const int DailyHealthRecovery = 2;

    /// <summary>Saúde perdida num dia de necessidades negligenciadas.</summary>
    public const int DailyHealthNeglect = 3;
}
