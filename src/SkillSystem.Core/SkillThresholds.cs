namespace SkillSystem.Core;

/// <summary>
/// Curva de aprendizado. Como no The Sims 2, cada nível custa mais que o
/// anterior: alcançar o nível <c>L</c> exige <c>10 × L × (L + 1)</c> pontos
/// acumulados (nível 1 = 20, nível 5 = 300, nível 10 = 1.100).
/// </summary>
public static class SkillThresholds
{
    public const int MaxLevel = 10;

    /// <summary>Pontos ganhos por hora de prática com fator de aprendizado 1.</summary>
    public const int PointsPerHour = 10;

    /// <summary>Pontos acumulados necessários para alcançar <paramref name="level"/>.</summary>
    public static int PointsForLevel(int level)
    {
        if (level is < 0 or > MaxLevel)
            throw new ArgumentOutOfRangeException(nameof(level), level, $"level must be 0..{MaxLevel}");
        return 10 * level * (level + 1);
    }

    /// <summary>Teto de pontos de uma habilidade (o do nível máximo).</summary>
    public static int MaxPoints => PointsForLevel(MaxLevel);

    /// <summary>Nível correspondente a uma quantidade de pontos.</summary>
    public static int LevelForPoints(int points)
    {
        int level = 0;
        while (level < MaxLevel && points >= PointsForLevel(level + 1))
            level++;
        return level;
    }
}
