namespace NeedsSystem.Core;

/// <summary>Uma necessidade de um personagem cruzou o limiar crítico.</summary>
public delegate void NeedEventHandler(string characterId, NeedKind need);

/// <summary>
/// Necessidades por personagem (D13, MVP). Núcleo puro: decai com o tempo
/// que o chamador informar (<see cref="AdvanceHours"/>), sobe com
/// <see cref="Satisfy"/> e avisa quando uma necessidade fica crítica ou se
/// recupera. Não conhece relógio nem engine — o mundo liga a hora cheia aqui.
/// </summary>
public sealed class NeedsTracker
{
    private static readonly int NeedCount = NeedInfo.All.Count;

    private readonly Dictionary<string, float[]> _values = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Disparado quando uma necessidade desce abaixo de <see cref="NeedsThresholds.CriticalLevel"/>.</summary>
    public event NeedEventHandler? BecameCritical;

    /// <summary>Disparado quando uma necessidade crítica volta ao nível ou acima dele.</summary>
    public event NeedEventHandler? Recovered;

    /// <summary>Personagens acompanhados.</summary>
    public IEnumerable<string> Characters => _values.Keys;

    /// <summary>Passa a acompanhar um personagem (idempotente: não reinicia quem já existe).</summary>
    public void Track(string characterId, float startValue = NeedsThresholds.StartValue)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new ArgumentException("characterId required", nameof(characterId));
        if (_values.ContainsKey(characterId))
            return;

        var values = new float[NeedCount];
        Array.Fill(values, Clamp(startValue));
        _values[characterId] = values;
    }

    public bool IsTracked(string characterId) =>
        characterId is not null && _values.ContainsKey(characterId);

    /// <summary>Valor atual (0..100). Lança se o personagem não é acompanhado.</summary>
    public float Get(string characterId, NeedKind kind) => ValuesOf(characterId)[(int)kind];

    public bool IsCritical(string characterId, NeedKind kind) =>
        Get(characterId, kind) < NeedsThresholds.CriticalLevel;

    /// <summary>
    /// Define o valor diretamente, sem disparar eventos — para restaurar um save.
    /// </summary>
    public void Set(string characterId, NeedKind kind, float value) =>
        ValuesOf(characterId)[(int)kind] = Clamp(value);

    /// <summary>Sobe uma necessidade (comer, dormir, conversar…). Dispara <see cref="Recovered"/>.</summary>
    public void Satisfy(string characterId, NeedKind kind, float amount)
    {
        if (amount < 0f)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "amount must be >= 0");
        Change(characterId, ValuesOf(characterId), kind, amount);
    }

    /// <summary>
    /// Passa o tempo para todos os acompanhados: cada necessidade cai
    /// <see cref="NeedsThresholds.DecayPerHour"/> × horas.
    /// </summary>
    public void AdvanceHours(float hours)
    {
        if (hours < 0f)
            throw new ArgumentOutOfRangeException(nameof(hours), hours, "hours must be >= 0");

        // Cópia: um ouvinte de BecameCritical pode passar a acompanhar alguém.
        foreach (var (characterId, values) in _values.ToArray())
            foreach (var kind in NeedInfo.All)
                Change(characterId, values, kind, -NeedsThresholds.DecayPerHour(kind) * hours);
    }

    /// <summary>Humor de 0 a 100: a média das necessidades.</summary>
    public int Mood(string characterId) =>
        (int)Math.Round(ValuesOf(characterId).Average(), MidpointRounding.AwayFromZero);

    /// <summary>A necessidade mais baixa (a que o jogador deveria resolver primeiro).</summary>
    public NeedKind MostUrgent(string characterId)
    {
        var values = ValuesOf(characterId);
        int lowest = 0;
        for (int i = 1; i < values.Length; i++)
            if (values[i] < values[lowest])
                lowest = i;
        return (NeedKind)lowest;
    }

    private void Change(string characterId, float[] values, NeedKind kind, float delta)
    {
        float before = values[(int)kind];
        float after = Clamp(before + delta);
        values[(int)kind] = after;

        bool wasCritical = before < NeedsThresholds.CriticalLevel;
        bool isCritical = after < NeedsThresholds.CriticalLevel;
        if (!wasCritical && isCritical)
            BecameCritical?.Invoke(characterId, kind);
        else if (wasCritical && !isCritical)
            Recovered?.Invoke(characterId, kind);
    }

    private float[] ValuesOf(string characterId) =>
        characterId is not null && _values.TryGetValue(characterId, out var values)
            ? values
            : throw new KeyNotFoundException($"Personagem '{characterId}' não tem necessidades acompanhadas.");

    private static float Clamp(float value) => Math.Clamp(value, NeedsThresholds.Min, NeedsThresholds.Max);
}
