namespace SkillSystem.Core;

/// <summary>
/// Habilidades. As sete primeiras são as do The Sims 2 base; Jardinagem vem do
/// Seasons (lá é um distintivo). Os nomes do enum são os mesmos que as carreiras
/// usam em <c>CareerLevel.RequiredSkills</c> ("Charisma", "Logic"…), então o mapa
/// de requisitos sai direto de <see cref="CharacterSkills.AsRequirementMap"/>.
/// </summary>
public enum Skill
{
    Cooking,
    Mechanical,
    Charisma,
    Body,
    Logic,
    Creativity,
    Cleaning,
    Gardening,
}
