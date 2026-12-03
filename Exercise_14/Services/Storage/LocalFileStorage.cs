namespace Exercise.Service;

public class LocalFileStorage : IFileStorage
{
    private readonly string _rootPath;

    public LocalFileStorage(IWebHostEnvironment env, IConfiguration config)
    {
        // Resolves to a sibling folder outside the project root by default (e.g., ../uploads)
        var configuredPath = config["Storage:RootPath"] ?? Path.Combine("..", "capstone-uploads");
        _rootPath = Path.GetFullPath(Path.Combine(env.ContentRootPath, configuredPath));
        Directory.CreateDirectory(_rootPath);
    }

    public async Task<string> SaveAsync(Stream content, string extension, string subfolder, CancellationToken ct = default)
    {
        var folderPath = Path.Combine(_rootPath, subfolder);
        Directory.CreateDirectory(folderPath);

        // Exercise 6: Generate a GUID filename to prevent path traversal and collisions
        var storedFileName = $"{Guid.NewGuid():N}{extension.ToLowerInvariant()}";
        var fullPath = Path.Combine(folderPath, storedFileName);

        await using var fileStream = new FileStream(
            fullPath, FileMode.CreateNew, FileAccess.Write, FileShare.None, 81920, useAsync: true);

        await content.CopyToAsync(fileStream, ct);

        return Path.Combine(subfolder, storedFileName).Replace('\\', '/');
    }

    public Task<Stream?> OpenReadAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = GetSafeFullPath(relativePath);
        if (!File.Exists(fullPath))
            return Task.FromResult<Stream?>(null);

        Stream stream = new FileStream(
            fullPath, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
        return Task.FromResult<Stream?>(stream);
    }

    public Task DeleteAsync(string relativePath, CancellationToken ct = default)
    {
        var fullPath = GetSafeFullPath(relativePath);
        if (File.Exists(fullPath))
            File.Delete(fullPath);

        return Task.CompletedTask;
    }

    private string GetSafeFullPath(string relativePath)
    {
        var fullPath = Path.GetFullPath(Path.Combine(_rootPath, relativePath));
        if (!fullPath.StartsWith(_rootPath, StringComparison.OrdinalIgnoreCase))
            throw new UnauthorizedAccessException("Invalid storage path.");
        return fullPath;
    }
}