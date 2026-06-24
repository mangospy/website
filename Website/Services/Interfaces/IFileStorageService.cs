using Microsoft.AspNetCore.Http;

namespace Website.Services.Interfaces;

public interface IFileStorageService
{
    Task<(string RelativePath, string StoredFileName, string ContentType, long FileSizeBytes)> SaveAsync(
        IFormFile file,
        string folder,
        string[] allowedExtensions,
        long maxFileSizeBytes,
        CancellationToken cancellationToken = default);

    Task DeleteIfExistsAsync(string relativePath, CancellationToken cancellationToken = default);
}
