using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using LatexService.Application.Services;

namespace LatexService.Infrastructure.Services;

public class LocalLatexCompiler : ILatexCompiler
{
    private const int TimeoutMs = 15000; // 15s timeout limit

    public async Task<CompilationResult> CompileAsync(string latexCode, CancellationToken ct = default)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "latex_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        var texPath = Path.Combine(tempDir, "resume.tex");
        var pdfPath = Path.Combine(tempDir, "resume.pdf");
        var logPath = Path.Combine(tempDir, "resume.log");

        try
        {
            // Write code to .tex file
            await File.WriteAllTextAsync(texPath, latexCode, Encoding.UTF8, ct);

            // Configure ProcessStartInfo safely to prevent command injection
            var psi = new ProcessStartInfo
            {
                FileName = "pdflatex",
                WorkingDirectory = tempDir,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                UseShellExecute = false,
                CreateNoWindow = true
            };

            // Add arguments as direct parameter list
            psi.ArgumentList.Add("-interaction=nonstopmode");
            psi.ArgumentList.Add("-halt-on-error");
            psi.ArgumentList.Add("resume.tex");

            using var process = new Process();
            process.StartInfo = psi;

            var outputBuilder = new StringBuilder();
            var errorBuilder = new StringBuilder();

            process.OutputDataReceived += (s, e) => { if (e.Data != null) outputBuilder.AppendLine(e.Data); };
            process.ErrorDataReceived += (s, e) => { if (e.Data != null) errorBuilder.AppendLine(e.Data); };

            process.Start();
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();

            // Wait with timeout
            using var cts = new CancellationTokenSource(TimeoutMs);
            using var linkedCts = CancellationTokenSource.CreateLinkedTokenSource(ct, cts.Token);

            try
            {
                await process.WaitForExitAsync(linkedCts.Token);
            }
            catch (OperationCanceledException)
            {
                if (!process.HasExited)
                {
                    process.Kill(entireProcessTree: true);
                }
                return new CompilationResult
                {
                    Success = false,
                    ErrorMessage = "Compilation timed out after 15 seconds.",
                    Logs = outputBuilder.ToString()
                };
            }

            var logs = outputBuilder.ToString();
            var errors = errorBuilder.ToString();

            if (process.ExitCode != 0 || !File.Exists(pdfPath))
            {
                return new CompilationResult
                {
                    Success = false,
                    ErrorMessage = $"pdflatex compiler failed with exit code {process.ExitCode}. {errors}",
                    Logs = logs
                };
            }

            // Success, read PDF
            var pdfBytes = await File.ReadAllBytesAsync(pdfPath, ct);

            return new CompilationResult
            {
                Success = true,
                PdfBytes = pdfBytes,
                Logs = logs
            };
        }
        catch (Exception ex)
        {
            return new CompilationResult
            {
                Success = false,
                ErrorMessage = $"Fatal exception during compilation: {ex.Message}",
                Logs = ex.ToString()
            };
        }
        finally
        {
            // Clean up files and directory safely
            try
            {
                if (Directory.Exists(tempDir))
                {
                    Directory.Delete(tempDir, recursive: true);
                }
            }
            catch { /* Ignore cleanup failures */ }
        }
    }
}
