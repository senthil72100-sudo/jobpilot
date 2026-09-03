FROM mcr.microsoft.com/dotnet/sdk:8.0 AS build
WORKDIR /app

# Copy everything
COPY . .

# Restore and publish
RUN dotnet restore "backend/services/ResumeService/src/ResumeService.Api/ResumeService.Api.csproj"
RUN dotnet publish "backend/services/ResumeService/src/ResumeService.Api/ResumeService.Api.csproj" -c Release -o /out

FROM mcr.microsoft.com/dotnet/aspnet:8.0 AS runtime
WORKDIR /app
COPY --from=build /out .

EXPOSE 8080
ENTRYPOINT ["dotnet", "ResumeService.Api.dll"]
