namespace localmarket_preordersystem.Application.Auth.Login
{
    public sealed record AuthResultDto(
        string Token,
        DateTime ExpiresAtUtc,
        int UserId,
        string Role,
        int? ProducerId);
}