using System.Threading;
using System.Threading.Tasks;

namespace LatexService.Application.Services;

public interface ILatexCompiler
{
    Task<CompilationResult> CompileAsync(string latexCode, CancellationToken ct = default);
}

public class CompilationResult
{
    public bool Success { get; set; }
    public byte[]? PdfBytes { get; set; }
    public string Logs { get; set; } = string.Empty;
    public string ErrorMessage { get; set; } = string.Empty;
}
