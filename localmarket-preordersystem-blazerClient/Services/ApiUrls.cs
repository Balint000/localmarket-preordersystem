namespace localmarket_preordersystem.Services;

public sealed class ApiUrls(string publicBaseUrl)
{
    private readonly string _base = publicBaseUrl.TrimEnd('/');

    public string? Image(string? relativePath)
        => string.IsNullOrWhiteSpace(relativePath) ? null : _base + "/" + relativePath.TrimStart('/');
}
