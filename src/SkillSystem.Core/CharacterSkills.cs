namespace SkillSystem.Core;

/// <summary>
/// Habilidades de UM personagem: pontos acumulados por habilidade, com o nível
/// (0..10) derivado da curva de <see cref="SkillThresholds"/>. Estado mutável só
/// por dentro do núcleo; quem pratica é o <see cref="SkillTracker"/>.
/// </summary>
public sealed class CharacterSkills
{
    /// <summary>Todas as habilidades, em ordem.</summary>
    public static IReadOnlyList<Skill> AllSkills { get; } = Enum.GetValues<Skill>();

    private readonly Dictionary<Skill, int> _points = new();

    internal CharacterSkills(string characterId)
    {
        CharacterId = characterId;
        foreach (var skill in AllSkills)
            _points[skill] = 0;
    }

    public string CharacterId { get; }

    /// <summary>Pontos acumulados numa habilidade.</summary>
    public int PointsIn(Skill skill) => _points[skill];

    /// <summary>Nível atual (0..10) de uma habilidade.</summary>
    public int this[Skill skill] => SkillThresholds.LevelForPoints(_points[skill]);

    /// <summary>Pontos que faltam para o próximo nível (0 no nível máximo).</summary>
    public int PointsToNextLevel(Skill skill)
    {
        int level = this[skill];
        return level >= SkillThresholds.MaxLevel
            ? 0
            : SkillThresholds.PointsForLevel(level + 1) - _points[skill];
    }

    /// <summary>
    /// Níveis por nome de habilidade ("Charisma" → 3), sem distinção de
    /// maiúsculas: é o formato de <c>CareerContext.Skills</c>.
    /// </summary>
    public IReadOnlyDictionary<string, int> AsRequirementMap() =>
        AllSkills.ToDictionary(s => s.ToString(), s => this[s], StringComparer.OrdinalIgnoreCase);

    /// <summary>Soma pontos (com teto) e devolve quantos níveis foram ganhos.</summary>
    internal int AddPoints(Skill skill, int points)
    {
        int before = this[skill];
        _points[skill] = Math.Min(_points[skill] + points, SkillThresholds.MaxPoints);
        return this[skill] - before;
    }
}
