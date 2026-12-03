namespace localmarket_preordersystem.Application.Common.Interfaces;

public interface IImageStorage
{
    Task<string> SaveAsync(byte[] content, string extension, CancellationToken cancellationToken = default);

    Task DeleteAsync(string fileName, CancellationToken cancellationToken = default);
}
