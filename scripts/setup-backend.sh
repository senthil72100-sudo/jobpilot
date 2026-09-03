#!/bin/bash
set -e

ROOT_DIR=$(pwd)
SERVICES_DIR="$ROOT_DIR/backend/services"
SHARED_DIR="$ROOT_DIR/backend/shared"

GREEN='\033[0;32m'
BLUE='\033[0;34m'
NC='\033[0m'

log() { echo -e "${BLUE}▶ $1${NC}"; }
ok()  { echo -e "${GREEN}✓ $1${NC}"; }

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

  ok "$NAME created"
  cd "$ROOT_DIR"
}

log "Setting up JobPilot backend monorepo..."
mkdir -p "$SERVICES_DIR" "$SHARED_DIR"

log "Creating shared libraries..."
cd "$SHARED_DIR"
dotnet new classlib -n "JobPilot.Contracts" --framework net8.0 -o "JobPilot.Contracts" --force
dotnet new classlib -n "JobPilot.Shared"    --framework net8.0 -o "JobPilot.Shared"    --force
ok "Shared libraries created"
cd "$ROOT_DIR"

create_service "IdentityService"
create_service "ProfileService"
create_service "JobSearchService"
create_service "McpService"
create_service "AiOrchestrator"

log "Creating ApiGateway..."
mkdir -p "$SERVICES_DIR/ApiGateway"
cd "$SERVICES_DIR/ApiGateway"
dotnet new webapi -n "ApiGateway" --framework net8.0 -o "src/ApiGateway" --no-openapi --force
dotnet new sln --force
dotnet sln add "src/ApiGateway"
ok "ApiGateway created"
cd "$ROOT_DIR"

log "Creating root solution..."
dotnet new sln --force
find backend/services -name "*.csproj" | xargs dotnet sln add
find backend/shared   -name "*.csproj" | xargs dotnet sln add
ok "Root solution created"

echo ""
ok "Backend scaffold complete!"
