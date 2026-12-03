namespace Exercise.Service;


public interface IFileStorage
{
    Task<string> SaveAsync(Stream content, string extension, string subfolder, CancellationToken ct = default);
    Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct = default);
    Task DeleteAsync(string relativePath, CancellationToken ct = default);
}