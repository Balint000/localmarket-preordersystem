using localmarket_preordersystem.Application.Markets.Layout;

namespace localmarket_preordersystem.api.Contracts.Markets;

public sealed record MarketLayoutRequest(int Columns, int Rows, IReadOnlyList<StallInput> Stalls);
