namespace localmarket_preordersystem.api.Contracts.Producers;

public sealed record AssignStallRequest(int StallNumber, bool Swap = false);
