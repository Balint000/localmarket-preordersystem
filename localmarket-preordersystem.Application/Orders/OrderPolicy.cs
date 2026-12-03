namespace localmarket_preordersystem.Application.Orders
{
    public sealed record OrderPolicy(TimeSpan CustomerCancellationCutoff)
    {
        public static OrderPolicy Default { get; } = new(TimeSpan.FromHours(12));
    }
}
