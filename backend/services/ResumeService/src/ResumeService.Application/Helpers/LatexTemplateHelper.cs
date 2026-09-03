using System.Text;
using System.Text.Json;

namespace ResumeService.Application.Helpers;

public static class LatexTemplateHelper
{
    public static string EscapeLatex(string? text)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;

        var sb = new StringBuilder();
        foreach (var ch in text)
        {
            switch (ch)
            {
                case '\\': sb.Append(@"\textbackslash{}"); break;
                case '&': sb.Append(@"\&"); break;
                case '%': sb.Append(@"\%"); break;
                case '$': sb.Append(@"\$"); break;
                case '#': sb.Append(@"\#"); break;
                case '_': sb.Append(@"\_"); break;
                case '{': sb.Append(@"\{"); break;
                case '}': sb.Append(@"\}"); break;
                case '~': sb.Append(@"\textasciitilde{}"); break;
                case '^': sb.Append(@"\textasciicircum{}"); break;
                default: sb.Append(ch); break;
            }
        }
        return sb.ToString();
    }

    public static string GenerateLatex(string candidateName, string email, string? phone, string? location, string jsonContent)
    {
        var options = new JsonSerializerOptions { PropertyNameCaseInsensitive = true };
        var payload = JsonSerializer.Deserialize<ResumeJsonPayload>(jsonContent, options) ?? new();

        var sb = new StringBuilder();
        
        // Header
        sb.AppendLine(@"\documentclass[10pt,letterpaper]{article}");
        sb.AppendLine(@"\usepackage[left=0.75in,top=0.6in,right=0.75in,bottom=0.6in]{geometry}");
        sb.AppendLine(@"\usepackage{hyperref}");
        sb.AppendLine(@"\usepackage{enumitem}");
        sb.AppendLine(@"\usepackage{titlesec}");
        sb.AppendLine(@"\usepackage{xcolor}");
        sb.AppendLine(@"\pagestyle{empty}");
        
        // Custom formatting
        sb.AppendLine(@"\definecolor{primary}{HTML}{1E3A8A}"); // Dark Blue
        sb.AppendLine(@"\titleformat{\section}{\large\bfseries\color{primary}}{}{0em}{}[\titlerule]");
        sb.AppendLine(@"\titlespacing{\section}{0pt}{12pt}{6pt}");
        sb.AppendLine(@"\setlist[itemize]{leftmargin=12pt,topsep=2pt,partopsep=0pt,parsep=0pt,itemsep=2pt}");
        
        sb.AppendLine(@"\begin{document}");
        
        // Title Header (skip empty lines so LaTeX does not error with "\no line here to end")
        sb.AppendLine(@"\begin{center}");
        var name = EscapeLatex(candidateName);
        if (!string.IsNullOrWhiteSpace(name))
        {
            sb.AppendLine($"    {{\\Huge \\bfseries \\color{{primary}} {name}}} \\\\ [4pt]");
        }

        var contactBits = new List<string>();
        if (!string.IsNullOrWhiteSpace(location)) contactBits.Add(EscapeLatex(location));
        if (!string.IsNullOrWhiteSpace(phone)) contactBits.Add(EscapeLatex(phone));
        if (!string.IsNullOrWhiteSpace(email)) contactBits.Add($@"\href{{mailto:{EscapeLatex(email)}}}{{{EscapeLatex(email)}}}");
        if (contactBits.Any())
        {
            sb.AppendLine("    " + string.Join(" | ", contactBits));
        }
        sb.AppendLine(@"\end{center}");
        
        // Summary Section
        if (!string.IsNullOrEmpty(payload.Summary))
        {
            sb.AppendLine(@"\section*{Professional Summary}");
            sb.AppendLine(EscapeLatex(payload.Summary));
        }

        // Skills Section
        if (payload.Skills != null && payload.Skills.Any())
        {
            sb.AppendLine(@"\section*{Core Competencies}");
            var escapedSkills = payload.Skills.Select(EscapeLatex);
            sb.AppendLine(string.Join(" $\\bullet$ ", escapedSkills));
        }

        // Experience Section
        if (payload.Experience != null && payload.Experience.Any())
        {
            sb.AppendLine(@"\section*{Professional Experience}");
            foreach (var exp in payload.Experience)
            {
                sb.AppendLine(@"\noindent");
                sb.AppendLine($"{{\\bfseries {EscapeLatex(exp.Company)}}} \\hfill {{\\itshape {EscapeLatex(exp.Period)}}} \\\\");
                sb.AppendLine($"{{\\itshape {EscapeLatex(exp.Role)}}} \\\\ [2pt]");
                
                if (exp.Bullets != null && exp.Bullets.Any())
                {
                    sb.AppendLine(@"\begin{itemize}");
                    foreach (var bullet in exp.Bullets)
                    {
                        sb.AppendLine($"    \\item {EscapeLatex(bullet)}");
                    }
                    sb.AppendLine(@"\end{itemize}");
                }
                sb.AppendLine(@"\vspace{6pt}");
            }
        }

        // Projects Section
        if (payload.Projects != null && payload.Projects.Any())
        {
            sb.AppendLine(@"\section*{Key Projects}");
            foreach (var proj in payload.Projects)
            {
                sb.AppendLine(@"\noindent");
                sb.AppendLine($"{{\\bfseries {EscapeLatex(proj.Title)}}} \\\\");
                sb.AppendLine($"{EscapeLatex(proj.Description)} \\\\ [4pt]");
            }
        }
        
        sb.AppendLine(@"\end{document}");

        return sb.ToString();
    }

    private class ResumeJsonPayload
    {
        public string Summary { get; set; } = string.Empty;
        public List<string> Skills { get; set; } = new();
        public List<ExperienceItem> Experience { get; set; } = new();
        public List<ProjectItem> Projects { get; set; } = new();
    }

    private class ExperienceItem
    {
        public string Company { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Period { get; set; } = string.Empty;
        public List<string> Bullets { get; set; } = new();
    }

    private class ProjectItem
    {
        public string Title { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
    }
}
