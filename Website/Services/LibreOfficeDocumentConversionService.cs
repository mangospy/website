using System.Diagnostics;
using Website.Services.Interfaces;

namespace Website.Services;

public class LibreOfficeDocumentConversionService : IDocumentConversionService
{
    private static readonly string[] Executables = ["soffice", "libreoffice"];

    public async Task<bool> TryConvertToPdfAsync(string sourceFilePath, string outputPdfPath, CancellationToken cancellationToken = default)
    {
        if (!File.Exists(sourceFilePath))
        {
            return false;
        }

        var outputDirectory = Path.GetDirectoryName(outputPdfPath);
        if (string.IsNullOrWhiteSpace(outputDirectory))
        {
            return false;
        }

        Directory.CreateDirectory(outputDirectory);

        foreach (var executable in Executables)
        {
            try
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = executable,
                    Arguments = $"--headless --convert-to pdf --outdir \"{outputDirectory}\" \"{sourceFilePath}\"",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                };

                using var process = Process.Start(startInfo);
                if (process is null)
                {
                    continue;
                }

                await process.WaitForExitAsync(cancellationToken);

                if (process.ExitCode != 0)
                {
                    continue;
                }

                var generatedPath = Path.Combine(outputDirectory, Path.GetFileNameWithoutExtension(sourceFilePath) + ".pdf");
                if (File.Exists(generatedPath))
                {
                    if (!string.Equals(generatedPath, outputPdfPath, StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(generatedPath, outputPdfPath, overwrite: true);
                    }

                    return File.Exists(outputPdfPath) || File.Exists(generatedPath);
                }
            }
            catch
            {
                // Swallow conversion errors and let caller handle fallback.
            }
        }

        return File.Exists(outputPdfPath);
    }
}
