FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /src

COPY ["src/ProfileService.Api/ProfileService.Api.csproj", "src/ProfileService.Api/"]
COPY ["src/ProfileService.Application/ProfileService.Application.csproj", "src/ProfileService.Application/"]
COPY ["src/ProfileService.Domain/ProfileService.Domain.csproj", "src/ProfileService.Domain/"]
COPY ["src/ProfileService.Infrastructure/ProfileService.Infrastructure.csproj", "src/ProfileService.Infrastructure/"]

RUN dotnet restore "src/ProfileService.Api/ProfileService.Api.csproj"

COPY . .
RUN dotnet publish "src/ProfileService.Api/ProfileService.Api.csproj" \
    -c Release -o /app/publish

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
EXPOSE 8080
ENV ASPNETCORE_URLS=http://+:8080

COPY --from=build /app/publish .
ENTRYPOINT ["dotnet", "ProfileService.Api.dll"]
