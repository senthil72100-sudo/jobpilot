FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/McpService.Api/McpService.Api.csproj", "src/McpService.Api/"]
COPY ["src/McpService.Application/McpService.Application.csproj", "src/McpService.Application/"]
COPY ["src/McpService.Domain/McpService.Domain.csproj", "src/McpService.Domain/"]
COPY ["src/McpService.Infrastructure/McpService.Infrastructure.csproj", "src/McpService.Infrastructure/"]

RUN dotnet restore "src/McpService.Api/McpService.Api.csproj"

COPY . .
RUN dotnet publish "src/McpService.Api/McpService.Api.csproj" \
    -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "McpService.Api.dll"]
