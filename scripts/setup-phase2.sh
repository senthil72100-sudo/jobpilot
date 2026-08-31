#!/bin/bash
set -e

ROOT_DIR=$(pwd)
SERVICES_DIR="$ROOT_DIR/backend/services"
SHARED_DIR="$ROOT_DIR/backend/shared"

log() { echo -e "\033[0;34m▶ $1\033[0m"; }
ok()  { echo -e "\033[0;32m✓ $1\033[0m"; }

create_service() {
  local NAME=$1
  local DIR="$SERVICES_DIR/$NAME"
  log "Creating $NAME..."
  mkdir -p "$DIR"
  cd "$DIR"

  dotnet new webapi   -n "${NAME}.Api"            --framework net8.0 -o "src/${NAME}.Api"            --no-openapi --force
  dotnet new classlib -n "${NAME}.Application"    --framework net8.0 -o "src/${NAME}.Application"    --force
  dotnet new classlib -n "${NAME}.Domain"         --framework net8.0 -o "src/${NAME}.Domain"         --force
  dotnet new classlib -n "${NAME}.Infrastructure" --framework net8.0 -o "src/${NAME}.Infrastructure" --force

  dotnet new sln --force
  dotnet sln add "src/${NAME}.Api"
  dotnet sln add "src/${NAME}.Application"
  dotnet sln add "src/${NAME}.Domain"
  dotnet sln add "src/${NAME}.Infrastructure"

  dotnet add "src/${NAME}.Api"            reference "src/${NAME}.Application"
  dotnet add "src/${NAME}.Api"            reference "src/${NAME}.Infrastructure"
  dotnet add "src/${NAME}.Application"   reference "src/${NAME}.Domain"
  dotnet add "src/${NAME}.Infrastructure" reference "src/${NAME}.Domain"

  # Link shared contracts
  dotnet add "src/${NAME}.Application"   reference "$SHARED_DIR/JobPilot.Contracts/JobPilot.Contracts.csproj"
  dotnet add "src/${NAME}.Infrastructure" reference "$SHARED_DIR/JobPilot.Shared/JobPilot.Shared.csproj"

  ok "$NAME created"
  cd "$ROOT_DIR"
}

create_service "ResumeService"
create_service "LatexService"

log "Adding Phase 2 services to root solution..."
dotnet sln add "$SERVICES_DIR/ResumeService/src/ResumeService.Api/ResumeService.Api.csproj"
dotnet sln add "$SERVICES_DIR/ResumeService/src/ResumeService.Application/ResumeService.Application.csproj"
dotnet sln add "$SERVICES_DIR/ResumeService/src/ResumeService.Domain/ResumeService.Domain.csproj"
dotnet sln add "$SERVICES_DIR/ResumeService/src/ResumeService.Infrastructure/ResumeService.Infrastructure.csproj"

dotnet sln add "$SERVICES_DIR/LatexService/src/LatexService.Api/LatexService.Api.csproj"
dotnet sln add "$SERVICES_DIR/LatexService/src/LatexService.Application/LatexService.Application.csproj"
dotnet sln add "$SERVICES_DIR/LatexService/src/LatexService.Domain/LatexService.Domain.csproj"
dotnet sln add "$SERVICES_DIR/LatexService/src/LatexService.Infrastructure/LatexService.Infrastructure.csproj"

ok "Phase 2 scaffolding complete!"
