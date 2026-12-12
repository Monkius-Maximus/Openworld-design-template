using System.Text.Json;
using EconomySystem.Core.Careers;
using EconomySystem.Core.Market;
using NeedsSystem.Core;
using RelationshipSystem.Core;

namespace WorldSimulation.Core;

/// <summary>
/// Save do mundo (D41, resolve a D28): um único JSON versionado com uma seção
/// por sistema, no mesmo padrão do <see cref="MarketStateSerializer"/> —
/// round-trip puro de string, sem IO (a engine é dona do arquivo).
/// <para>
/// O save guarda <b>estado</b>, não <b>conteúdo</b>: fichas de personagem,
/// domicílios e carreiras disponíveis vêm da fábrica do mundo (como os
/// catálogos), e o save é aplicado por cima (<see cref="WorldSnapshot.ApplyTo"/>).
/// Ids que o mundo não conhece são ignorados.
/// </para>
/// Persistido: mercado (embutido, no formato do MarketStateSerializer),
/// minuto do dia, relacionamentos (trilhas, atração, flags, modificadores,
/// sentimentos), aspiração e desejos pendentes, caixa, carreira e tolerância
/// do repo-man por domicílio, necessidades e objetos construídos.
/// Não persistido: log de eventos, histórico de transações do caixa, modo
/// atual (sempre volta a Exploring) e histórico do gráfico do mercado.
/// </summary>
public static class WorldStateSerializer
{
    public const int CurrentVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    /// <summary>Serializa o estado do mundo (e os objetos construídos) para JSON indentado.</summary>
    public static string ToJson(GameWorld world, IEnumerable<PlacedObjectRecord>? placedObjects = null)
    {
        ArgumentNullException.ThrowIfNull(world);

        using var marketDoc = JsonDocument.Parse(MarketStateSerializer.ToJson(world.Market));

        var data = new WorldSaveData
        {
            Version = CurrentVersion,
            Market = marketDoc.RootElement.Clone(),
            MinuteOfDay = world.Clock.MinuteOfDay,
            Relationships = world.Relationships.All.Select(r => new RelationshipDto
            {
                From = r.FromId,
                To = r.ToId,
                FriendshipDaily = r.Value.Daily,
                FriendshipLifetime = r.Value.Lifetime,
                RomanceDaily = r.Romance.Daily,
                RomanceLifetime = r.Romance.Lifetime,
                Attraction = r.AttractionScore,
                Flags = r.Flags.Select(f => f.ToString()).OrderBy(f => f, StringComparer.Ordinal).ToList(),
                Modifiers = r.Modifiers.Where(m => !m.IsExpired).Select(m => new ModifierDto
                {
                    Name = m.Name,
                    Value = m.Value,
                    RemainingHours = m.RemainingHours,
                }).ToList(),
                Sentiments = r.Sentiments.Where(s => !s.IsExpired).Select(s => new SentimentDto
                {
                    Type = s.Type.ToString(),
                    Intensity = s.Intensity,
                    IsLongTerm = s.IsLongTerm,
                    RemainingHours = s.RemainingHours,
                }).ToList(),
            }).ToList(),
            Characters = world.CharacterIds.Select(id => new CharacterDto
            {
                Id = id,
                Aspiration = world.WantsAndFears.MeterFor(id).Score,
                PendingDesires = world.WantsAndFears.DesiresOf(id).Select(d => d.Id).ToList(),
                Needs = world.Needs.IsTracked(id)
                    ? NeedInfo.All.ToDictionary(k => k.ToString(), k => world.Needs.Get(id, k))
                    : new Dictionary<string, float>(),
            }).ToList(),
            Households = world.Households.Select(h => new HouseholdDto
            {
                Id = h.Id,
                Balance = h.Funds.Balance,
                RepoGraceDaysRemaining = h.RepoGraceDaysRemaining,
                Careers = h.Careers.Values.Select(c => new CareerDto
                {
                    CharacterId = c.CharacterId,
                    CareerId = c.Career.Id,
                    Level = c.CurrentLevel,
                }).ToList(),
            }).ToList(),
            PlacedObjects = (placedObjects ?? Array.Empty<PlacedObjectRecord>()).Select(p => new PlacedObjectDto
            {
                ItemId = p.ItemId,
                X = p.X,
                Y = p.Y,
                Rotation = p.Rotation,
            }).ToList(),
        };

        return JsonSerializer.Serialize(data, Options);
    }

    /// <summary>
    /// Lê um save. Valida a versão e reconstrói o mercado embutido (com o
    /// <paramref name="marketHistory"/> opcional anexado). O resto do estado é
    /// aplicado depois, com <see cref="WorldSnapshot.ApplyTo"/>, sobre um mundo
    /// montado em cima de <see cref="WorldSnapshot.Market"/>.
    /// </summary>
    public static WorldSnapshot Parse(string json, MarketHistory? marketHistory = null)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new ArgumentException("Save JSON required", nameof(json));

        var data = JsonSerializer.Deserialize<WorldSaveData>(json, Options)
            ?? throw new InvalidDataException("Save do mundo desserializou como nulo.");

        if (data.Version < 1 || data.Version > CurrentVersion)
            throw new InvalidDataException(
                $"Versão de save do mundo desconhecida: {data.Version} (suportadas 1..{CurrentVersion}).");

        if (data.Market.ValueKind != JsonValueKind.Object)
            throw new InvalidDataException("Save do mundo sem a seção do mercado.");

        var market = MarketStateSerializer.FromJson(data.Market.GetRawText(), marketHistory);
        var placed = data.PlacedObjects
            .Select(p => new PlacedObjectRecord(p.ItemId, p.X, p.Y, p.Rotation))
            .ToList();

        return new WorldSnapshot(market, placed, data);
    }

    // ---- aplicação (chamada por WorldSnapshot.ApplyTo) ----

    internal static void Apply(WorldSaveData data, GameWorld world)
    {
        ArgumentNullException.ThrowIfNull(world);

        if (data.MinuteOfDay is >= 0f and < WorldClock.MinutesPerDay)
            world.Clock.RestoreMinuteOfDay(data.MinuteOfDay);

        foreach (var dto in data.Relationships)
            ApplyRelationship(world.Relationships.Get(dto.From, dto.To), dto);

        var known = new HashSet<string>(world.CharacterIds, StringComparer.OrdinalIgnoreCase);
        foreach (var dto in data.Characters.Where(c => known.Contains(c.Id)))
            ApplyCharacter(world, dto);

        foreach (var dto in data.Households)
        {
            var home = world.Households.FirstOrDefault(
                h => string.Equals(h.Id, dto.Id, StringComparison.OrdinalIgnoreCase));
            if (home is not null)
                ApplyHousehold(home, dto);
        }
    }

    private static void ApplyRelationship(Relationship rel, RelationshipDto dto)
    {
        rel.Value.Reset();
        rel.Value.ApplyDaily(dto.FriendshipDaily);
        rel.Value.ApplyLifetime(dto.FriendshipLifetime);
        rel.Romance.Reset();
        rel.Romance.ApplyDaily(dto.RomanceDaily);
        rel.Romance.ApplyLifetime(dto.RomanceLifetime);
        rel.AttractionScore = dto.Attraction;

        rel.Flags.Clear();
        foreach (var flag in dto.Flags)
            if (Enum.TryParse(flag, out RelationshipFlag parsed))
                rel.Flags.Add(parsed);

        rel.Modifiers.Clear();
        foreach (var mod in dto.Modifiers)
            rel.AddModifier(new RelationshipModifier
            {
                Name = mod.Name,
                Value = mod.Value,
                RemainingHours = mod.RemainingHours,
            });

        rel.ClearSentiments();
        foreach (var s in dto.Sentiments)
            if (Enum.TryParse(s.Type, out SentimentType type))
                rel.AddSentiment(new Sentiment
                {
                    Type = type,
                    Intensity = s.Intensity,
                    IsLongTerm = s.IsLongTerm,
                    RemainingHours = s.RemainingHours,
                });
    }

    private static void ApplyCharacter(GameWorld world, CharacterDto dto)
    {
        var meter = world.WantsAndFears.MeterFor(dto.Id);
        meter.Apply((int)Math.Round(dto.Aspiration - meter.Score, MidpointRounding.AwayFromZero));

        // Desejos são conteúdo (têm predicado): a fábrica os recria e o save só
        // diz quais continuam pendentes — os realizados são removidos.
        var pending = new HashSet<string>(dto.PendingDesires, StringComparer.OrdinalIgnoreCase);
        foreach (var desire in world.WantsAndFears.DesiresOf(dto.Id).ToList())
            if (!pending.Contains(desire.Id))
                world.WantsAndFears.Remove(dto.Id, desire.Id);

        if (!world.Needs.IsTracked(dto.Id))
            return;
        foreach (var (name, value) in dto.Needs)
            if (Enum.TryParse(name, out NeedKind kind))
                world.Needs.Set(dto.Id, kind, value);
    }

    private static void ApplyHousehold(EconomySystem.Core.Household home, HouseholdDto dto)
    {
        home.Funds.ForceAdjust(dto.Balance - home.Funds.Balance);
        home.RepoGraceDaysRemaining = dto.RepoGraceDaysRemaining;

        foreach (var career in dto.Careers)
        {
            if (!CareerLibrary.All.TryGetValue(career.CareerId, out var definition))
                continue;

            if (!home.Careers.TryGetValue(career.CharacterId, out var state)
                || !string.Equals(state.Career.Id, definition.Id, StringComparison.OrdinalIgnoreCase))
            {
                state = new EconomySystem.Core.CareerState { CharacterId = career.CharacterId, Career = definition };
                home.Careers[career.CharacterId] = state;
            }

            int target = Math.Clamp(career.Level, 1, definition.MaxLevel);
            while (state.CurrentLevel < target)
                state.Promote();
            while (state.CurrentLevel > target)
                state.Demote();
        }
    }

    // ---- DTOs (schema v1) ----

    internal sealed class WorldSaveData
    {
        public int Version { get; set; }
        public JsonElement Market { get; set; }
        public float MinuteOfDay { get; set; } = -1f;
        public List<RelationshipDto> Relationships { get; set; } = new();
        public List<CharacterDto> Characters { get; set; } = new();
        public List<HouseholdDto> Households { get; set; } = new();
        public List<PlacedObjectDto> PlacedObjects { get; set; } = new();
    }

    internal sealed class RelationshipDto
    {
        public string From { get; set; } = string.Empty;
        public string To { get; set; } = string.Empty;
        public float FriendshipDaily { get; set; }
        public float FriendshipLifetime { get; set; }
        public float RomanceDaily { get; set; }
        public float RomanceLifetime { get; set; }
        public int Attraction { get; set; }
        public List<string> Flags { get; set; } = new();
        public List<ModifierDto> Modifiers { get; set; } = new();
        public List<SentimentDto> Sentiments { get; set; } = new();
    }

    internal sealed class ModifierDto
    {
        public string Name { get; set; } = string.Empty;
        public float Value { get; set; }
        public float RemainingHours { get; set; }
    }

    internal sealed class SentimentDto
    {
        public string Type { get; set; } = string.Empty;
        public float Intensity { get; set; } = 1f;
        public bool IsLongTerm { get; set; }
        public float RemainingHours { get; set; }
    }

    internal sealed class CharacterDto
    {
        public string Id { get; set; } = string.Empty;
        public float Aspiration { get; set; }
        public List<string> PendingDesires { get; set; } = new();
        public Dictionary<string, float> Needs { get; set; } = new();
    }

    internal sealed class HouseholdDto
    {
        public string Id { get; set; } = string.Empty;
        public int Balance { get; set; }
        public int RepoGraceDaysRemaining { get; set; }
        public List<CareerDto> Careers { get; set; } = new();
    }

    internal sealed class CareerDto
    {
        public string CharacterId { get; set; } = string.Empty;
        public string CareerId { get; set; } = string.Empty;
        public int Level { get; set; } = 1;
    }

    internal sealed class PlacedObjectDto
    {
        public string ItemId { get; set; } = string.Empty;
        public int X { get; set; }
        public int Y { get; set; }
        public int Rotation { get; set; }
    }
}

/// <summary>
/// Save do mundo já lido (D41): o mercado reconstruído, os objetos construídos
/// e o restante do estado, pronto para <see cref="ApplyTo"/>.
/// Uso: <c>var snap = WorldStateSerializer.Parse(json);
/// var world = DemoWorldFactory.Create(snap.Market); snap.ApplyTo(world);</c>
/// </summary>
public sealed class WorldSnapshot
{
    private readonly WorldStateSerializer.WorldSaveData _data;

    internal WorldSnapshot(
        CurrencyMarket market,
        IReadOnlyList<PlacedObjectRecord> placedObjects,
        WorldStateSerializer.WorldSaveData data)
    {
        Market = market;
        PlacedObjects = placedObjects;
        _data = data;
    }

    /// <summary>Mercado do save — monte o mundo em cima dele.</summary>
    public CurrencyMarket Market { get; }

    /// <summary>Objetos construídos, para a engine recolocar.</summary>
    public IReadOnlyList<PlacedObjectRecord> PlacedObjects { get; }

    /// <summary>Aplica relógio, relacionamentos, personagens e domicílios sobre o mundo.</summary>
    public void ApplyTo(GameWorld world) => WorldStateSerializer.Apply(_data, world);
}
