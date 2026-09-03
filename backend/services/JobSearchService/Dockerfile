FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/JobSearchService.Api/JobSearchService.Api.csproj", "src/JobSearchService.Api/"]
COPY ["src/JobSearchService.Application/JobSearchService.Application.csproj", "src/JobSearchService.Application/"]
COPY ["src/JobSearchService.Domain/JobSearchService.Domain.csproj", "src/JobSearchService.Domain/"]
COPY ["src/JobSearchService.Infrastructure/JobSearchService.Infrastructure.csproj", "src/JobSearchService.Infrastructure/"]

RUN dotnet restore "src/JobSearchService.Api/JobSearchService.Api.csproj"

COPY . .
RUN dotnet publish "src/JobSearchService.Api/JobSearchService.Api.csproj" \
    -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "JobSearchService.Api.dll"]
