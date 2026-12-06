namespace NeedsSystem.Core;

/// <summary>
/// Necessidades do MVP (D13), no espírito dos "motives" do The Sims 2. Cada
/// uma vai de <see cref="NeedsThresholds.Min"/> (esgotada) a
/// <see cref="NeedsThresholds.Max"/> (plenamente satisfeita).
/// </summary>
public enum NeedKind
{
    Hunger,
    Energy,
    Hygiene,
    Fun,
    Social,
}

/// <summary>Nomes de exibição das necessidades (pt-BR), como os DisplayName dos catálogos.</summary>
public static class NeedInfo
{
    /// <summary>Todas as necessidades, na ordem de exibição.</summary>
    public static IReadOnlyList<NeedKind> All { get; } = Enum.GetValues<NeedKind>();

    public static string DisplayName(NeedKind kind) => kind switch
    {
        NeedKind.Hunger => "Fome",
        NeedKind.Energy => "Energia",
        NeedKind.Hygiene => "Higiene",
        NeedKind.Fun => "Diversão",
        NeedKind.Social => "Social",
        _ => kind.ToString(),
    };
}
