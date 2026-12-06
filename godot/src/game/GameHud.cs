using System;
using System.Collections.Generic;
using Godot;

namespace BuildSystem.Game;

/// <summary>
/// HUD do mundo: relógio/caixa/aspiração (topo), prompt contextual
/// ("[F] Interagir…") e as últimas linhas do log de eventos do GameWorld.
/// Só apresentação — quem produz o texto é o GameManager.
/// </summary>
public partial class GameHud : Control
{
    private const int MaxLogLines = 7;

    [Export] public Label StatusLabel { get; set; } = null!;
    [Export] public Label PromptLabel { get; set; } = null!;
    [Export] public Label LogLabel { get; set; } = null!;

    private readonly Queue<string> _log = new();

    // Linha das necessidades (D13): criada em código logo abaixo do status,
    // para não exigir edição da cena.
    private Label _needsLabel = null!;

    public override void _Ready()
    {
        if (StatusLabel is null) throw new InvalidOperationException($"{nameof(GameHud)} requires {nameof(StatusLabel)}.");
        if (PromptLabel is null) throw new InvalidOperationException($"{nameof(GameHud)} requires {nameof(PromptLabel)}.");
        if (LogLabel is null) throw new InvalidOperationException($"{nameof(GameHud)} requires {nameof(LogLabel)}.");

        StatusLabel.Text = string.Empty;
        PromptLabel.Text = string.Empty;
        LogLabel.Text = string.Empty;

        _needsLabel = new Label { Text = string.Empty };
        Node parent = StatusLabel.GetParent();
        if (parent is Container)
        {
            // Num contêiner (VBox etc.) basta entrar logo depois do status.
            parent.AddChild(_needsLabel);
            parent.MoveChild(_needsLabel, StatusLabel.GetIndex() + 1);
        }
        else
        {
            // Posicionamento livre: logo abaixo do status.
            parent.AddChild(_needsLabel);
            _needsLabel.Position = StatusLabel.Position + new Vector2(0f, StatusLabel.Size.Y + 4f);
        }
    }

    public void SetStatus(string text) => StatusLabel.Text = text;

    /// <summary>Mostra as necessidades do jogador (texto pronto, montado pelo GameManager).</summary>
    public void SetNeeds(string text) => _needsLabel.Text = text;

    public void SetPrompt(string text) => PromptLabel.Text = text;

    public void Log(string message)
    {
        _log.Enqueue(message);
        while (_log.Count > MaxLogLines)
            _log.Dequeue();
        LogLabel.Text = string.Join("\n", _log);
    }
}
