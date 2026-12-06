namespace WorldSimulation.Core;

/// <summary>
/// Modos mutuamente exclusivos do mundo jogável (D40). Um único valor
/// substitui as flags booleanas que a camada de engine cruzava a cada frame:
/// estados híbridos como "construção ativa com menu aberto" deixam de ser
/// representáveis.
/// </summary>
public enum GameMode
{
    /// <summary>Andando pelo mundo: o jogador controla o personagem e o tempo corre.</summary>
    Exploring,

    /// <summary>Menu de interação com um NPC aberto (modal).</summary>
    Dialogue,

    /// <summary>Painel do mercado aberto (modal).</summary>
    Market,

    /// <summary>Modo construção: a câmera fica livre, o personagem para e o tempo pausa.</summary>
    Build,
}

/// <summary>
/// Máquina de modos do mundo (D40). Núcleo puro: a engine pede transições e
/// lê as capacidades derivadas (<see cref="PlayerControlEnabled"/>,
/// <see cref="ClockRunning"/>…) em vez de combinar flags. Regras:
/// <list type="bullet">
/// <item>De <see cref="GameMode.Exploring"/> se vai a qualquer modo.</item>
/// <item><see cref="GameMode.Build"/> e <see cref="GameMode.Market"/> trocam entre si
/// direto (abrir um fecha o outro).</item>
/// <item><see cref="GameMode.Dialogue"/> só começa a partir de Exploring e só termina
/// voltando a Exploring: a conversa precisa ser fechada antes de outra coisa.</item>
/// </list>
/// O relógio do mundo só corre em Exploring — como no The Sims 2, construir e
/// usar menus pausa a simulação.
/// </summary>
public sealed class GameModeMachine
{
    /// <summary>Modo atual (começa em Exploring).</summary>
    public GameMode Current { get; private set; } = GameMode.Exploring;

    /// <summary>Disparado a cada troca efetiva de modo: (anterior, novo).</summary>
    public event Action<GameMode, GameMode>? ModeChanged;

    /// <summary>O jogador pode mover o personagem.</summary>
    public bool PlayerControlEnabled => Current == GameMode.Exploring;

    /// <summary>O relógio do mundo avança.</summary>
    public bool ClockRunning => Current == GameMode.Exploring;

    /// <summary>A construção aceita cliques, rotação e demolição.</summary>
    public bool BuildInputEnabled => Current == GameMode.Build;

    /// <summary>O jogador pode iniciar interações com NPCs e ações de necessidade.</summary>
    public bool CanAct => Current == GameMode.Exploring;

    /// <summary>Diz se a transição do modo atual para <paramref name="target"/> é permitida.</summary>
    public bool CanEnter(GameMode target) => CanTransition(Current, target);

    /// <summary>Regra de transição, exposta para testes e para a UI desabilitar atalhos.</summary>
    public static bool CanTransition(GameMode from, GameMode to)
    {
        if (from == to)
            return true;
        if (to == GameMode.Exploring)
            return true;
        if (from == GameMode.Exploring)
            return true;
        if (from == GameMode.Dialogue || to == GameMode.Dialogue)
            return false;
        return true; // Build ↔ Market
    }

    /// <summary>
    /// Tenta entrar em <paramref name="target"/>. Retorna false (sem mudar nada)
    /// se a regra proíbe. Entrar no modo atual é um no-op bem-sucedido.
    /// </summary>
    public bool TryEnter(GameMode target)
    {
        if (!CanEnter(target))
            return false;
        if (target != Current)
            Set(target);
        return true;
    }

    /// <summary>Sai de <paramref name="mode"/> para Exploring, se ele for o atual.</summary>
    public bool Exit(GameMode mode)
    {
        if (mode == GameMode.Exploring || Current != mode)
            return false;
        Set(GameMode.Exploring);
        return true;
    }

    /// <summary>Alterna: sai de <paramref name="mode"/> se ativo, senão tenta entrar.</summary>
    public bool Toggle(GameMode mode) => Current == mode ? Exit(mode) : TryEnter(mode);

    private void Set(GameMode next)
    {
        var previous = Current;
        Current = next;
        ModeChanged?.Invoke(previous, next);
    }
}
