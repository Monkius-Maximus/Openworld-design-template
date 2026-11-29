namespace RelationshipSystem.Core;

/// <summary>
/// Traço discreto de personalidade (estilo The Sims 3), complementar à
/// <see cref="Personality"/> contínua do The Sims 2. É dado de personagem: mora
/// aqui, e a economia o lê pela camada <c>Integration/</c>. Os efeitos de cada
/// traço na carreira ficam em <c>EconomySystem.Core.Integration.CareerTraitWeights</c>.
/// </summary>
public enum PersonalityTrait
{
    /// <summary>Promoções mais prováveis; custo leve de bem-estar (ansiedade).</summary>
    Ambitious,

    /// <summary>Promoções mais prováveis; custo alto de bem-estar (esgotamento).</summary>
    Workaholic,

    /// <summary>Promoções menos prováveis; recupera bem-estar (descansa).</summary>
    Lazy,

    /// <summary>Leve bônus de promoção e de salário.</summary>
    Charismatic,
}
