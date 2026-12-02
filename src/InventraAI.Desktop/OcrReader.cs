using System.Diagnostics;
using System.IO;

namespace InventraAI.Desktop;

internal static class OcrReader
{
    public static async Task<string> ReadAsync(string image, string language)
    {
        if (new FileInfo(image).Length > 15 * 1024 * 1024)
            throw new ArgumentException("Görsel 15 MB sınırını aşıyor. / Image exceeds 15 MB.");

        var executable = Environment.GetEnvironmentVariable("INVENTRA_TESSERACT") ?? "tesseract";
        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false, RedirectStandardOutput = true,
            RedirectStandardError = true, CreateNoWindow = true
        };
        foreach (var argument in new[] { image, "stdout", "-l", language })
            start.ArgumentList.Add(argument);

        using var process = Process.Start(start)!;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(35));
        var output = process.StandardOutput.ReadToEndAsync(timeout.Token);
        var errors = process.StandardError.ReadToEndAsync(timeout.Token);
        try
        {
            await process.WaitForExitAsync(timeout.Token);
            var result = await output;
            await errors;
            if (process.ExitCode != 0)
                throw new InvalidOperationException("Tesseract could not read the image.");
            return result.Trim();
        }
        catch (OperationCanceledException)
        {
            if (!process.HasExited)
                process.Kill(entireProcessTree: true);
            throw new TimeoutException("Tesseract timed out.");
        }
    }
}
