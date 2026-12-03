namespace localmarket_preordersystem.Application.Common.Models
{
    public sealed record ExportFile(string FileName, string ContentType, byte[] Content);

    public enum ExportFormat { Json = 1, Csv = 2 }
}
