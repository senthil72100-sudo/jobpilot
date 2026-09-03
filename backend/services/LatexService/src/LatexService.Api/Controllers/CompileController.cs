using System.Threading;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Mvc;
using LatexService.Application.Services;

namespace LatexService.Api.Controllers;

[ApiController]
[Route("api/v1/latex")]
public class CompileController : ControllerBase
{
    private readonly ILatexCompiler _compiler;

    public CompileController(ILatexCompiler compiler)
    {
        _compiler = compiler;
    }

    [HttpPost("compile")]
    public async Task<IActionResult> Compile([FromBody] CompileRequest request, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(request.LatexCode))
        {
            return BadRequest(new { message = "LaTeX code cannot be empty." });
        }

        var result = await _compiler.CompileAsync(request.LatexCode, ct);
        if (!result.Success)
        {
            return BadRequest(new 
            { 
                message = "LaTeX compilation failed.", 
                error = result.ErrorMessage,
                logs = result.Logs
            });
        }

        return File(result.PdfBytes!, "application/pdf", "resume.pdf");
    }
}

public class CompileRequest
{
    public string LatexCode { get; set; } = string.Empty;
}
