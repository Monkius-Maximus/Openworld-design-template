using System;
using System.Collections.Generic;
using System.IO;
using BuildSystem.Movement;
using EconomySystem.Core.Market;
using Godot;
using NeedsSystem.Core;
using WorldSimulation.Core;

namespace BuildSystem.Game;

/// <summary>
/// Maestro da cena 3D: dono do <see cref="GameWorld"/> (montado pelo
/// DemoWorldFactory sobre o mercado carregado pelo MarketController), avança
/// o relógio do mundo a partir do delta real e alimenta o HUD com status,
/// prompt e log.
/// <para>
/// Quem detém o input é a <see cref="GameModeMachine"/> (D40): as teclas M, B
/// e F viram pedidos de transição, e cada troca de modo aplica de uma vez o
/// painel, a construção, o controle do jogador e a pausa do relógio. Nenhuma
/// combinação de flags é recalculada por frame.
/// </para>
/// Deve ser o ÚLTIMO nó da cena, para que os _Ready dos demais já tenham rodado.
/// </summary>
public partial class GameManager : Node
{
    [Export] public PlayerController3D Player { get; set; } = null!;
    [Export] public MarketController MarketController { get; set; } = null!;
    [Export] public GameHud Hud { get; set; } = null!;
    [Export] public InteractionMenu Menu { get; set; } = null!;
    [Export] public BuildController3D Build { get; set; } = null!;

    /// <summary>Ritmo do tempo: minutos de jogo por segundo real (2 → 1 dia = 12 min).</summary>
    [Export] public float GameMinutesPerRealSecond { get; set; } = 2f;

    public GameWorld World { get; private set; } = null!;

    /// <summary>Modo atual do jogo (D40). Fonte única de quem detém o input.</summary>
    public GameModeMachine Modes { get; } = new();

    /// <summary>Arquivo do save do mundo (D41): um JSON com todos os sistemas, mercado incluso.</summary>
    public const string SavePath = "user://world_save.json";

    private readonly List<Npc3D> _npcs = new();
    private Npc3D? _nearest;
    private double _statusTimer;
    private string _savePath = string.Empty;

    public override void _Ready()
    {
        if (Player is null) throw new InvalidOperationException($"{nameof(GameManager)} requires {nameof(Player)}.");
        if (MarketController is null) throw new InvalidOperationException($"{nameof(GameManager)} requires {nameof(MarketController)}.");
        if (Hud is null) throw new InvalidOperationException($"{nameof(GameManager)} requires {nameof(Hud)}.");
        if (Menu is null) throw new InvalidOperationException($"{nameof(GameManager)} requires {nameof(Menu)}.");
        if (Build is null) throw new InvalidOperationException($"{nameof(GameManager)} requires {nameof(Build)}.");

        // Save do mundo (D41). Sem save, o mundo nasce sobre o mercado que o
        // MarketController já carregou (migra o market_state.json antigo).
        _savePath = ProjectSettings.GlobalizePath(SavePath);
        WorldSnapshot? snapshot = LoadSnapshot();
        if (snapshot is not null)
            MarketController.UseMarket(snapshot.Market);

        World = DemoWorldFactory.Create(MarketController.Market);
        snapshot?.ApplyTo(World);
        if (snapshot is not null)
            Build.Restore(snapshot.PlacedObjects);

        World.EventLogged += message => Hud.Log(message);
        Menu.Bind(World);

        // A partir daqui todo "salvar" do mercado salva o mundo inteiro.
        MarketController.SaveOverride = SaveWorld;
        World.Clock.DayElapsed += SaveWorld;   // autosave a cada novo dia (após o tick)
        Build.Changed += SaveWorld;            // construir/demolir também salva

        // A máquina de modos assume as teclas M e B (antes cada controlador
        // alternava o próprio estado) e o fechamento do menu volta a Exploring.
        MarketController.HandlesToggleInput = false;
        Build.HandlesToggleInput = false;
        Menu.Closed += () => Modes.Exit(GameMode.Dialogue);
        Modes.ModeChanged += (_, _) => ApplyMode();
        ApplyMode();

        foreach (Node node in GetTree().GetNodesInGroup(Npc3D.GroupName))
            if (node is Npc3D npc)
                _npcs.Add(npc);

        Hud.Log("Mundo iniciado: aproxime-se de um vizinho e pressione F.");
        Hud.Log("B constrói, M abre o mercado, botão direito mira. Menus e construção pausam o tempo.");
        Hud.Log("Necessidades: 1 come, 2 descansa, 3 toma banho.");
        if (snapshot is not null)
            Hud.Log($"Save carregado: dia {World.Market.Calendar.CurrentDay}, " +
                    $"{snapshot.PlacedObjects.Count} objeto(s) construído(s).");
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && World is not null)
            SaveWorld();
    }

    /// <summary>Grava o mundo inteiro (mercado embutido) em <see cref="SavePath"/>.</summary>
    public void SaveWorld()
    {
        try
        {
            var dir = Path.GetDirectoryName(_savePath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            // Grava num temporário e troca: um crash no meio não corrompe o save.
            string temp = _savePath + ".tmp";
            File.WriteAllText(temp, WorldStateSerializer.ToJson(World, Build.Snapshot()));
            File.Move(temp, _savePath, overwrite: true);
        }
        catch (Exception e)
        {
            GD.PushError($"Falha ao salvar o mundo em '{_savePath}': {e.Message}");
        }
    }

    private WorldSnapshot? LoadSnapshot()
    {
        if (!File.Exists(_savePath))
            return null;
        try
        {
            return WorldStateSerializer.Parse(File.ReadAllText(_savePath), MarketController.History);
        }
        catch (Exception e)
        {
            GD.PushWarning($"Save do mundo inválido em '{_savePath}' ({e.Message}); começando um novo.");
            return null;
        }
    }

    public override void _Process(double delta)
    {
        if (Modes.ClockRunning)
            World.AdvanceMinutes((float)delta * GameMinutesPerRealSecond);

        _nearest = Modes.CanAct ? FindNearestNpcInRange() : null;

        Hud.SetPrompt(_nearest is not null
            ? $"[F] Interagir com {_nearest.DisplayName}"
            : string.Empty);

        _statusTimer += delta;
        if (_statusTimer >= 0.25)
        {
            _statusTimer = 0;
            Hud.SetStatus(BuildStatusText());
            Hud.SetNeeds(BuildNeedsText());
        }
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("market_toggle"))
        {
            Modes.Toggle(GameMode.Market);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed("build_toggle"))
        {
            Modes.Toggle(GameMode.Build);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed("ui_cancel") && Modes.Current is GameMode.Market or GameMode.Build)
        {
            // Esc volta a explorar; o menu de conversa trata o próprio Esc.
            Modes.TryEnter(GameMode.Exploring);
            GetViewport().SetInputAsHandled();
        }
        else if (@event.IsActionPressed("interact") && _nearest is not null && Modes.TryEnter(GameMode.Dialogue))
        {
            Menu.Open(_nearest);
            GetViewport().SetInputAsHandled();
        }
        else if (Modes.CanAct && TryNeedAction(@event, out InteractionOutcome outcome))
        {
            Hud.Log(outcome.Message);
            Hud.SetNeeds(BuildNeedsText());
            GetViewport().SetInputAsHandled();
        }
    }

    /// <summary>Teclas 1/2/3: comer, descansar, tomar banho (D13).</summary>
    private bool TryNeedAction(InputEvent @event, out InteractionOutcome outcome)
    {
        const string player = DemoWorldFactory.PlayerId;
        if (@event.IsActionPressed("need_eat"))
            outcome = World.Eat(player);
        else if (@event.IsActionPressed("need_rest"))
            outcome = World.Rest(player);
        else if (@event.IsActionPressed("need_wash"))
            outcome = World.Wash(player);
        else
        {
            outcome = default;
            return false;
        }
        return true;
    }

    /// <summary>Barras em ASCII (a fonte padrão nem sempre tem glifos de bloco).</summary>
    private string BuildNeedsText()
    {
        const string player = DemoWorldFactory.PlayerId;
        if (!World.Needs.IsTracked(player))
            return string.Empty;

        var parts = new List<string>();
        foreach (NeedKind kind in NeedInfo.All)
        {
            float value = World.Needs.Get(player, kind);
            int filled = (int)Math.Round(value / 10f);
            string bar = new string('#', filled) + new string('-', 10 - filled);
            string alert = World.Needs.IsCritical(player, kind) ? "!" : string.Empty;
            parts.Add($"{NeedInfo.DisplayName(kind)} [{bar}]{alert}");
        }
        return string.Join("  ", parts) +
               $"   |   Humor {World.Needs.Mood(player)}   (1 comer {MarketRules.BaseCurrencySymbol}{WorldThresholds.MealCost} · 2 descansar · 3 banho)";
    }

    /// <summary>
    /// Aplica o modo atual a todos os controladores de uma vez. Só mexe no que
    /// mudou, para não reconstruir o painel ou a paleta à toa.
    /// </summary>
    private void ApplyMode()
    {
        bool market = Modes.Current == GameMode.Market;
        if (MarketController.Panel.Visible != market)
            MarketController.SetPanelOpen(market);

        bool build = Modes.Current == GameMode.Build;
        if (Build.BuildModeActive != build)
            Build.SetBuildMode(build);
        Build.InputEnabled = Modes.BuildInputEnabled;

        if (Modes.Current != GameMode.Dialogue && Menu.Visible)
            Menu.Close();

        Player.ControlEnabled = Modes.PlayerControlEnabled;
    }

    private static string ModeLabel(GameMode mode) => mode switch
    {
        GameMode.Dialogue => "Conversa (pausado)",
        GameMode.Market => "Mercado (pausado)",
        GameMode.Build => "Construção (pausado)",
        _ => "Explorando",
    };

    private Npc3D? FindNearestNpcInRange()
    {
        Npc3D? nearest = null;
        float bestDistance = float.MaxValue;
        foreach (Npc3D npc in _npcs)
        {
            if (!npc.PlayerInRange)
                continue;
            float distance = npc.GlobalPosition.DistanceSquaredTo(Player.GlobalPosition);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                nearest = npc;
            }
        }
        return nearest;
    }

    private string BuildStatusText()
    {
        SimulationCalendar calendar = World.Market.Calendar;
        var home = World.HouseholdOf(DemoWorldFactory.PlayerId);
        var meter = World.WantsAndFears.MeterFor(DemoWorldFactory.PlayerId);

        return $"Dia {calendar.CurrentDay} ({GameWorld.DayName(calendar.DayOfWeek)}) " +
               $"{World.Clock.HourOfDay:00}:{World.Clock.MinuteOfHour:00}   |   " +
               $"{MarketRules.BaseCurrencySymbol}{home?.Funds.Balance ?? 0}   |   " +
               $"Aspiração {meter.Score:0}   |   " +
               ModeLabel(Modes.Current);
    }
}
