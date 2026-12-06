namespace NeedsSystem.Core;

/// <summary>
/// Constantes de tuning das necessidades (mesmo papel dos demais *Thresholds).
/// Unidade de tempo: horas de jogo. Com o ritmo padrão da cena 3D
/// (2 min de jogo por segundo real), 1 hora de jogo = 30 s reais.
/// </summary>
public static class NeedsThresholds
{
    /// <summary>Necessidade esgotada.</summary>
    public const float Min = 0f;

    /// <summary>Necessidade plenamente satisfeita.</summary>
    public const float Max = 100f;

    /// <summary>Valor com que um personagem começa a ser acompanhado.</summary>
    public const float StartValue = 80f;

    /// <summary>Abaixo disto a necessidade é crítica (avisa o jogador, derruba o humor).</summary>
    public const float CriticalLevel = 20f;

    /// <summary>
    /// Queda por hora de jogo. A fome de 80 fica crítica em ~15 h; a energia,
    /// em ~20 h — o ritmo de um dia acordado.
    /// </summary>
    public static float DecayPerHour(NeedKind kind) => kind switch
    {
        NeedKind.Hunger => 4f,
        NeedKind.Energy => 3f,
        NeedKind.Hygiene => 2.5f,
        NeedKind.Fun => 3f,
        NeedKind.Social => 2f,
        _ => 0f,
    };
}
