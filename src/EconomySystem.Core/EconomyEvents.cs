namespace EconomySystem.Core;

/// <summary>Movimentação de caixa (entrada ou saída) num domicílio.</summary>
public delegate void MoneyEventHandler(string householdId, MoneyTransaction tx);

/// <summary>Conta entregue: valor devido e se foi paga.</summary>
public delegate void BillEventHandler(string householdId, int amountDue, bool paid);

/// <summary>Venda concluída num negócio: comprador, item e lucro.</summary>
public delegate void SaleEventHandler(string ownerId, string customerId, int profit);

/// <summary>Promoção: o personagem alcançou um novo nível de carreira.</summary>
public delegate void PromotionEventHandler(string characterId, CareerLevel newLevel);

/// <summary>Chance card resolvido: o desfecho escolhido pelo personagem.</summary>
public delegate void ChanceCardHandler(string characterId, ChanceCardOutcome outcome);

/// <summary>Recompensa de aspiração resgatada por um personagem.</summary>
public delegate void AspirationRedeemedHandler(string characterId, AspirationReward reward);

/// <summary>
/// Custo de bem-estar de um dia de trabalho, vindo dos traços (positivo = desgaste,
/// negativo = recuperação). Até o pilar de Bem-estar (T2) existir, é só emitido.
/// </summary>
public delegate void WellbeingDrainedHandler(string characterId, int amount);
