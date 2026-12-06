using System;
using System.IO;
using EconomySystem.Core.Market;
using Godot;

namespace BuildSystem;

/// <summary>
/// Dono do <see cref="CurrencyMarket"/> no jogo: carrega/salva o estado em
/// <c>user://market_state.json</c> e alterna o painel de moedas pela ação
/// <c>market_toggle</c> (tecla M). Espelha o estilo do BuildController:
/// dependências [Export] validadas em _Ready.
/// <para>
/// No mundo 3D (D40/D41) o <c>GameManager</c> assume o painel e a
/// persistência: desliga <see cref="HandlesToggleInput"/>, troca o mercado
/// pelo do save do mundo (<see cref="UseMarket"/>) e redireciona
/// <see cref="Save"/> via <see cref="SaveOverride"/>. Na cena 2D nada muda.
/// </para>
/// </summary>
public partial class MarketController : Node
{
    [Export] public CurrencyManagerPanel Panel { get; set; } = null!;

    private string _savePath = string.Empty;
    private readonly MarketHistory _history = new();
    private RandomEventGenerator _generator = null!;

    public CurrencyMarket Market { get; private set; } = null!;

    /// <summary>Histórico anexado ao mercado (o save do mundo reaproveita o mesmo).</summary>
    public MarketHistory History => _history;

    /// <summary>Se false, a tecla M é ignorada aqui (quem alterna é a máquina de modos).</summary>
    public bool HandlesToggleInput { get; set; } = true;

    /// <summary>Se definido, <see cref="Save"/> chama isto em vez de gravar market_state.json.</summary>
    public Action? SaveOverride { get; set; }

    /// <summary>Abre ou fecha o painel (atualizando-o ao abrir).</summary>
    public void SetPanelOpen(bool open)
    {
        Panel.Visible = open;
        if (open)
            Panel.Refresh();
    }

    /// <summary>Troca o mercado em uso (ex.: o mercado embutido no save do mundo).</summary>
    public void UseMarket(CurrencyMarket market)
    {
        Market = market ?? throw new ArgumentNullException(nameof(market));
        Panel.Refresh();
    }

    public override void _Ready()
    {
        if (Panel is null) throw new InvalidOperationException($"{nameof(MarketController)} requires {nameof(Panel)}.");

        _savePath = ProjectSettings.GlobalizePath("user://market_state.json");
        _generator = new RandomEventGenerator(seed: System.Environment.TickCount);
        Market = Load();
        Panel.Visible = false;
        Panel.Refresh();
    }

    /// <summary>
    /// Avança <paramref name="days"/> dias de simulação no mercado (v6): cada dia
    /// compõe inflação, grava a amostra no histórico e dá ao gerador estocástico
    /// a chance de programar um choque. Persiste ao final.
    /// </summary>
    public void AdvanceDays(int days)
    {
        for (int i = 0; i < days; i++)
        {
            Market.AdvanceDay();
            _generator.MaybeGenerate(Market);
        }
        Save();
    }

    /// <summary>Persiste o mercado no arquivo de save do usuário.</summary>
    public void Save()
    {
        if (SaveOverride is not null)
        {
            SaveOverride();
            return;
        }

        var dir = Path.GetDirectoryName(_savePath);
        if (!string.IsNullOrEmpty(dir))
            Directory.CreateDirectory(dir);
        File.WriteAllText(_savePath, MarketStateSerializer.ToJson(Market));
    }

    public override void _UnhandledInput(InputEvent @event)
    {
        if (HandlesToggleInput && @event.IsActionPressed("market_toggle"))
            SetPanelOpen(!Panel.Visible);
    }

    public override void _Notification(int what)
    {
        if (what == NotificationWMCloseRequest && Market is not null)
            Save();
    }

    private CurrencyMarket Load()
    {
        try
        {
            if (File.Exists(_savePath))
                return MarketStateSerializer.FromJson(File.ReadAllText(_savePath), _history);
        }
        catch (Exception e)
        {
            GD.PushWarning($"Save de mercado inválido em '{_savePath}' ({e.Message}); começando um novo.");
        }
        return new CurrencyMarket(history: _history);
    }
}
