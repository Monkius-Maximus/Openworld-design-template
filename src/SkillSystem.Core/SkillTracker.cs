namespace SkillSystem.Core;

/// <summary>Um personagem alcançou um novo nível numa habilidade.</summary>
public delegate void SkillLevelHandler(string characterId, Skill skill, int newLevel);

/// <summary>
/// Guarda as habilidades de cada personagem e processa a prática. Núcleo puro:
/// quem decide QUANTO se aprende (humor, traços) é o mundo, pelo
/// <c>learningFactor</c>. Espelha o <c>WellbeingTracker</c>.
/// </summary>
public sealed class SkillTracker
{
    private readonly Dictionary<string, CharacterSkills> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Disparado a cada nível ganho (uma vez por nível, mesmo num salto).</summary>
    public event SkillLevelHandler? LeveledUp;

    /// <summary>Registra um personagem (todas as habilidades em 0). Idempotente.</summary>
    public CharacterSkills Register(string characterId)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new ArgumentException("characterId required", nameof(characterId));

        if (!_byId.TryGetValue(characterId, out var skills))
        {
            skills = new CharacterSkills(characterId);
            _byId[characterId] = skills;
        }
        return skills;
    }

    public bool TryGet(string characterId, out CharacterSkills skills)
    {
        if (characterId is not null && _byId.TryGetValue(characterId, out var found))
        {
            skills = found;
            return true;
        }
        skills = null!;
        return false;
    }

    public CharacterSkills Get(string characterId) =>
        TryGet(characterId, out var s)
            ? s
            : throw new KeyNotFoundException($"Personagem '{characterId}' sem habilidades registradas.");

    public int Count => _byId.Count;

    /// <summary>Nível de um personagem numa habilidade; 0 para quem não está registrado.</summary>
    public int LevelOf(string characterId, Skill skill) =>
        TryGet(characterId, out var s) ? s[skill] : 0;

    /// <summary>
    /// Pratica uma habilidade por <paramref name="hours"/> horas. Ganha
    /// <c>horas × PointsPerHour × learningFactor</c> pontos (arredondado; teto no
    /// nível máximo) e dispara <see cref="LeveledUp"/> por nível alcançado.
    /// Devolve quantos níveis foram ganhos.
    /// </summary>
    public int Practice(string characterId, Skill skill, int hours, double learningFactor = 1.0)
    {
        if (hours < 0)
            throw new ArgumentOutOfRangeException(nameof(hours), hours, "hours must be >= 0");
        if (learningFactor < 0)
            throw new ArgumentOutOfRangeException(nameof(learningFactor), learningFactor, "learningFactor must be >= 0");

        var skills = Get(characterId);
        int before = skills[skill];
        int points = (int)Math.Round(hours * SkillThresholds.PointsPerHour * learningFactor,
            MidpointRounding.AwayFromZero);
        int gained = skills.AddPoints(skill, points);

        for (int level = before + 1; level <= before + gained; level++)
            LeveledUp?.Invoke(skills.CharacterId, skill, level);
        return gained;
    }
}
