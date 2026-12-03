namespace localmarket_preordersystem.Models;

public static class ProducerColor
{
    public const int Count = 8;

    public static string Css(int producerId) => $"pc-{((producerId % Count) + Count) % Count}";
}
