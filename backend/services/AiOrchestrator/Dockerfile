FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/AiOrchestrator.Api/AiOrchestrator.Api.csproj", "src/AiOrchestrator.Api/"]
COPY ["src/AiOrchestrator.Application/AiOrchestrator.Application.csproj", "src/AiOrchestrator.Application/"]
COPY ["src/AiOrchestrator.Domain/AiOrchestrator.Domain.csproj", "src/AiOrchestrator.Domain/"]
COPY ["src/AiOrchestrator.Infrastructure/AiOrchestrator.Infrastructure.csproj", "src/AiOrchestrator.Infrastructure/"]

RUN dotnet restore "src/AiOrchestrator.Api/AiOrchestrator.Api.csproj"

COPY . .
RUN dotnet publish "src/AiOrchestrator.Api/AiOrchestrator.Api.csproj" \
    -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "AiOrchestrator.Api.dll"]
