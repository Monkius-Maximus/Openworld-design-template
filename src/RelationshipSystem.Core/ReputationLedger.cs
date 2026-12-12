namespace RelationshipSystem.Core;

/// <summary>Faixa de reputação, para narração e UI.</summary>
public enum ReputationTier
{
    Infamous,
    Disreputable,
    Unknown,
    Respected,
    Admired,
}

/// <summary>A reputação de um personagem mudou; traz o novo valor e o motivo.</summary>
public delegate void ReputationChangedHandler(string characterId, int score, int delta, string reason);

/// <summary>A reputação de um personagem mudou de faixa.</summary>
public delegate void ReputationTierHandler(string characterId, ReputationTier from, ReputationTier to);

/// <summary>
/// Reputação pública de cada personagem (fase T3 de
/// <c>docs/tracos-carreira-design.md</c>), em [-100, +100]. Diferente do
/// relacionamento, que é de A para B, a reputação é o que TODO MUNDO ouviu
/// falar de alguém. Mora no núcleo de relações para a economia poder lê-la
/// (dependência unidirecional). Personagem nunca visto tem reputação 0.
/// </summary>
public sealed class ReputationLedger
{
    private readonly Dictionary<string, int> _scores = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Toda mudança de valor.</summary>
    public event ReputationChangedHandler? Changed;

    /// <summary>Só as mudanças de faixa (o que vale narrar).</summary>
    public event ReputationTierHandler? TierChanged;

    /// <summary>Reputação atual; 0 para quem nunca foi citado.</summary>
    public int ScoreOf(string characterId) =>
        characterId is not null && _scores.TryGetValue(characterId, out int score) ? score : 0;

    public ReputationTier TierOf(string characterId) => TierFor(ScoreOf(characterId));

    /// <summary>Faixa correspondente a um valor.</summary>
    public static ReputationTier TierFor(int score) => score switch
    {
        <= ReputationThresholds.Infamous => ReputationTier.Infamous,
        <= ReputationThresholds.Disreputable => ReputationTier.Disreputable,
        >= ReputationThresholds.Admired => ReputationTier.Admired,
        >= ReputationThresholds.Respected => ReputationTier.Respected,
        _ => ReputationTier.Unknown,
    };

    /// <summary>Personagens com reputação diferente de 0.</summary>
    public IReadOnlyDictionary<string, int> All => _scores;

    /// <summary>
    /// Ajusta a reputação (com clamp) por um motivo legível. Delta 0 não faz nada.
    /// </summary>
    public void Adjust(string characterId, int delta, string reason)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new ArgumentException("characterId required", nameof(characterId));
        if (string.IsNullOrWhiteSpace(reason))
            throw new ArgumentException("reason required", nameof(reason));
        if (delta == 0)
            return;

        Set(characterId, Math.Clamp(ScoreOf(characterId) + delta, ReputationThresholds.Min, ReputationThresholds.Max),
            reason);
    }

    /// <summary>
    /// Um dia passa: cada reputação volta <paramref name="step"/> pontos rumo a 0,
    /// como o daily dos relacionamentos sem contato.
    /// </summary>
    public void DailyDecay(int step = ReputationThresholds.DailyDecay)
    {
        if (step < 0)
            throw new ArgumentOutOfRangeException(nameof(step), step, "step must be >= 0");

        foreach (var (id, score) in _scores.ToArray())
        {
            int next = Math.Abs(score) <= step ? 0 : score - Math.Sign(score) * step;
            Set(id, next, "O tempo passou");
        }
    }

    /// <summary>
    /// Primeira impressão que um estranho tem de alguém com a reputação
    /// <paramref name="score"/>: <c>score × StrangerImpressionFactor</c>.
    /// </summary>
    public static float StrangerImpression(int score) => score * ReputationThresholds.StrangerImpressionFactor;

    private void Set(string characterId, int next, string reason)
    {
        int before = ScoreOf(characterId);
        if (next == before)
            return;

        if (next == 0)
            _scores.Remove(characterId);
        else
            _scores[characterId] = next;

        Changed?.Invoke(characterId, next, next - before, reason);
        var (from, to) = (TierFor(before), TierFor(next));
        if (from != to)
            TierChanged?.Invoke(characterId, from, to);
    }
}
