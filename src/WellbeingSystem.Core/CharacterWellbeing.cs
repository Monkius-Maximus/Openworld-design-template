namespace WellbeingSystem.Core;

/// <summary>
/// Bem-estar de UM personagem: quatro necessidades de curto prazo, uma saúde de
/// longo prazo (física e mental) e o humor que deriva das duas. Espelha o
/// <c>RelationshipValue</c>: estado mutável com setters privados e deltas com
/// clamp. Quem dispara eventos e ticks é o <see cref="WellbeingTracker"/>.
/// </summary>
public sealed class CharacterWellbeing
{
    /// <summary>Todas as necessidades, em ordem.</summary>
    public static IReadOnlyList<Need> AllNeeds { get; } = Enum.GetValues<Need>();

    private readonly Dictionary<Need, int> _needs = new();

    internal CharacterWellbeing(string characterId, bool autonomous)
    {
        CharacterId = characterId;
        Autonomous = autonomous;
        Health = WellbeingThresholds.StartingHealth;
        foreach (var need in AllNeeds)
            _needs[need] = WellbeingThresholds.StartingNeed;
    }

    public string CharacterId { get; }

    /// <summary>Livre-arbítrio: cuida sozinho das necessidades baixas.</summary>
    public bool Autonomous { get; set; }

    /// <summary>Saúde física e mental, [0, 100]. Desgastada pelo trabalho (traços).</summary>
    public int Health { get; private set; }

    /// <summary>Valor atual de uma necessidade, [0, 100].</summary>
    public int this[Need need] => _needs[need];

    /// <summary>Média simples das necessidades (base da recuperação de saúde).</summary>
    public int AverageNeeds =>
        (int)Math.Round(_needs.Values.Average(), MidpointRounding.AwayFromZero);

    /// <summary>
    /// Humor, [0, 100]: média das necessidades ponderada por
    /// <see cref="WellbeingPhysics.MoodWeight"/>, multiplicada por
    /// <c>(50 + Saúde/2) / 100</c> — saúde plena não pesa, saúde zero corta o
    /// humor pela metade. É a entrada <c>Mood</c> das promoções.
    /// </summary>
    public int Mood
    {
        get
        {
            double weighted = 0, totalWeight = 0;
            foreach (var (need, value) in _needs)
            {
                int weight = WellbeingPhysics.MoodWeight(need);
                weighted += weight * value;
                totalWeight += weight;
            }

            double healthFactor = (50 + Health / 2.0) / 100.0;
            int mood = (int)Math.Round(weighted / totalWeight * healthFactor, MidpointRounding.AwayFromZero);
            return Math.Clamp(mood, WellbeingThresholds.Min, WellbeingThresholds.Max);
        }
    }

    /// <summary>Repõe uma necessidade (comer, dormir, conversar…). <paramref name="amount"/> ≥ 0.</summary>
    public void Satisfy(Need need, int amount)
    {
        if (amount < 0)
            throw new ArgumentOutOfRangeException(nameof(amount), amount, "amount must be >= 0");
        Adjust(need, amount);
    }

    internal void Adjust(Need need, int delta) =>
        _needs[need] = Math.Clamp(_needs[need] + delta, WellbeingThresholds.Min, WellbeingThresholds.Max);

    internal void ChangeHealth(int delta) =>
        Health = Math.Clamp(Health + delta, WellbeingThresholds.Min, WellbeingThresholds.Max);
}
