namespace WellbeingSystem.Core;

/// <summary>Uma necessidade de um personagem cruzou um limiar.</summary>
public delegate void NeedEventHandler(string characterId, Need need);

/// <summary>A saúde de um personagem cruzou um limiar; traz o valor atual.</summary>
public delegate void HealthEventHandler(string characterId, int health);

/// <summary>
/// Pilar de Bem-estar (fase T2 de <c>docs/tracos-carreira-design.md</c>, MVP de
/// necessidades do D13). Guarda o <see cref="CharacterWellbeing"/> de cada
/// personagem (como o <c>RelationshipMatrix</c> guarda relacionamentos) e roda o
/// tempo: necessidades caem por hora, a saúde se ajusta por dia e o trabalho a
/// desgasta via <see cref="ApplyDrain"/>. Núcleo puro, sem dependências: quem
/// liga a economia e os relacionamentos é o mundo.
/// </summary>
public sealed class WellbeingTracker
{
    /// <summary>Humor assumido para quem não está registrado.</summary>
    public const int UnknownMood = 50;

    private readonly Dictionary<string, CharacterWellbeing> _byId = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Uma necessidade caiu abaixo de <see cref="WellbeingThresholds.CriticalNeed"/>.</summary>
    public event NeedEventHandler? NeedCritical;

    /// <summary>O livre-arbítrio repôs uma necessidade (o mundo pode cobrar, ex.: comida).</summary>
    public event NeedEventHandler? NeedAutoSatisfied;

    /// <summary>A saúde caiu abaixo de <see cref="WellbeingThresholds.LowHealth"/>.</summary>
    public event HealthEventHandler? HealthLow;

    /// <summary>
    /// Registra um personagem (necessidades e saúde iniciais). Se já existe,
    /// mantém o estado e só atualiza <paramref name="autonomous"/>.
    /// </summary>
    public CharacterWellbeing Register(string characterId, bool autonomous = true)
    {
        if (string.IsNullOrWhiteSpace(characterId))
            throw new ArgumentException("characterId required", nameof(characterId));

        if (_byId.TryGetValue(characterId, out var existing))
        {
            existing.Autonomous = autonomous;
            return existing;
        }

        var created = new CharacterWellbeing(characterId, autonomous);
        _byId[characterId] = created;
        return created;
    }

    public bool TryGet(string characterId, out CharacterWellbeing wellbeing)
    {
        if (characterId is not null && _byId.TryGetValue(characterId, out var found))
        {
            wellbeing = found;
            return true;
        }
        wellbeing = null!;
        return false;
    }

    public CharacterWellbeing Get(string characterId) =>
        TryGet(characterId, out var w)
            ? w
            : throw new KeyNotFoundException($"Personagem '{characterId}' sem bem-estar registrado.");

    public IEnumerable<CharacterWellbeing> All => _byId.Values;

    public int Count => _byId.Count;

    /// <summary>Humor atual; <see cref="UnknownMood"/> para quem não está registrado.</summary>
    public int MoodOf(string characterId) =>
        TryGet(characterId, out var w) ? w.Mood : UnknownMood;

    /// <summary>Está de mau humor (má companhia)? Falso para quem não está registrado.</summary>
    public bool IsInBadMood(string characterId) =>
        TryGet(characterId, out var w) && w.Mood < WellbeingThresholds.BadMood;

    /// <summary>
    /// Uma hora de jogo: cada necessidade cai pelo seu ritmo; quem é autônomo
    /// repõe a que ficar abaixo de <see cref="WellbeingThresholds.AutonomyThreshold"/>.
    /// </summary>
    public void HourTick()
    {
        foreach (var w in _byId.Values)
        {
            foreach (var need in CharacterWellbeing.AllNeeds)
            {
                int before = w[need];
                w.Adjust(need, -WellbeingPhysics.DecayPerHour(need));

                if (before >= WellbeingThresholds.CriticalNeed && w[need] < WellbeingThresholds.CriticalNeed)
                    NeedCritical?.Invoke(w.CharacterId, need);

                if (w.Autonomous && w[need] < WellbeingThresholds.AutonomyThreshold)
                {
                    w.Adjust(need, WellbeingThresholds.AutonomyRestore);
                    NeedAutoSatisfied?.Invoke(w.CharacterId, need);
                }
            }
        }
    }

    /// <summary>
    /// Gasta uma necessidade por uma atividade (estudar cansa, malhar esgota).
    /// Dispara <see cref="NeedCritical"/> se cruzar o limiar. Personagem não
    /// registrado é ignorado.
    /// </summary>
    public void Consume(string characterId, Need need, int amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "amount must be >= 0");
        if (!TryGet(characterId, out var w))
            return;

        int before = w[need];
        w.Adjust(need, -amount);
        if (before >= WellbeingThresholds.CriticalNeed && w[need] < WellbeingThresholds.CriticalNeed)
            NeedCritical?.Invoke(w.CharacterId, need);
    }

    /// <summary>
    /// Fim do dia: um dia confortável recupera saúde; um dia de necessidades
    /// negligenciadas a desgasta.
    /// </summary>
    public void DailyTick()
    {
        foreach (var w in _byId.Values)
        {
            int average = w.AverageNeeds;
            if (average >= WellbeingThresholds.ComfortableAverage)
                ChangeHealth(w, WellbeingPhysics.DailyHealthRecovery);
            else if (average < WellbeingThresholds.NeglectedAverage)
                ChangeHealth(w, -WellbeingPhysics.DailyHealthNeglect);
        }
    }

    /// <summary>
    /// Consome o custo de bem-estar de um dia de trabalho (o
    /// <c>WellbeingDrained</c> da economia): positivo desgasta a saúde, negativo
    /// recupera. Personagem não registrado é ignorado.
    /// </summary>
    public void ApplyDrain(string characterId, int amount)
    {
        if (TryGet(characterId, out var w))
            ChangeHealth(w, -amount);
    }

    private void ChangeHealth(CharacterWellbeing w, int delta)
    {
        int before = w.Health;
        w.ChangeHealth(delta);
        if (before >= WellbeingThresholds.LowHealth && w.Health < WellbeingThresholds.LowHealth)
            HealthLow?.Invoke(w.CharacterId, w.Health);
    }
}
