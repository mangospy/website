using Website.Services.Interfaces;

namespace Website.Services;

public class FileStorageService : IFileStorageService
{
    private readonly IWebHostEnvironment _environment;

    public FileStorageService(IWebHostEnvironment environment)
    {
        _environment = environment;
    }

    public async Task<(string RelativePath, string StoredFileName, string ContentType, long FileSizeBytes)> SaveAsync(
        IFormFile file,
        string folder,
        string[] allowedExtensions,
        long maxFileSizeBytes,
        CancellationToken cancellationToken = default)
    {
        if (file.Length <= 0)
        {
            throw new InvalidOperationException("File is empty.");
        }

        if (file.Length > maxFileSizeBytes)
        {
            throw new InvalidOperationException("File size exceeds allowed limit.");
        }

        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        if (!allowedExtensions.Contains(extension))
        {
            throw new InvalidOperationException("File type is not allowed.");
        }

        var uploadRoot = Path.Combine(_environment.WebRootPath, "uploads", folder);
        Directory.CreateDirectory(uploadRoot);

        var storedFileName = $"{Guid.NewGuid():N}{extension}";
        var fullPath = Path.Combine(uploadRoot, storedFileName);

        await using var stream = new FileStream(fullPath, FileMode.CreateNew);
        await file.CopyToAsync(stream, cancellationToken);

        var relativePath = Path.Combine("uploads", folder, storedFileName).Replace("\\", "/");

        return (relativePath, storedFileName, file.ContentType, file.Length);
    }

    public Task DeleteIfExistsAsync(string relativePath, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(relativePath))
        {
            return Task.CompletedTask;
        }

        var fullPath = Path.Combine(_environment.WebRootPath, relativePath.Replace("/", Path.DirectorySeparatorChar.ToString()));
        if (File.Exists(fullPath))
        {
            File.Delete(fullPath);
        }

        return Task.CompletedTask;
    }
}
