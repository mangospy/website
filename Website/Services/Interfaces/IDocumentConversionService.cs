namespace Website.Services.Interfaces;

public interface IDocumentConversionService
{
    Task<bool> TryConvertToPdfAsync(string sourceFilePath, string outputPdfPath, CancellationToken cancellationToken = default);
}
