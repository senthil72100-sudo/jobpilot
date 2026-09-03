using System;
using System.Collections.Generic;

namespace JobSearchService.Application;

public record JobSearchRequest(
    string Query,
    string? Location = null,
    string? EmploymentType = null,
    int Limit = 10
);

public record JobDto(
    Guid Id,
    string Title,
    string Company,
    string Location,
    string EmploymentType,
    string ExperienceRequired,
    string Salary,
    string Description,
    List<string> Skills,
    string Source,
    string SourceUrl,
    DateTime? PostedDate,
    string ApplicationUrl
);
