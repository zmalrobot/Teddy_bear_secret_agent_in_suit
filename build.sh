#!/usr/bin/env bash
set -euo pipefail

ROOT_DIR="$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)"
OUT_DIR="$ROOT_DIR/publish/linux"

cd "$ROOT_DIR"

dotnet restore ./Game/Game.csproj
dotnet build ./Game/Game.csproj -c Release

# Publish a framework-dependent, RID-specific build (produces an apphost executable).
# Override AssemblyName so the Linux binary is ./Game (per project requirement).
dotnet publish ./Game/Game.csproj \
  -c Release \
  -r linux-x64 \
  --self-contained false \
  -o "$OUT_DIR" \
  /p:AssemblyName=Game

# Publish the cross-platform launcher alongside the game.
dotnet publish ./Launcher/Launcher.csproj \
  -c Release \
  -r linux-x64 \
  --self-contained false \
  -o "$OUT_DIR" \
  /p:AssemblyName=Launcher

if [[ ! -f "$OUT_DIR/Game" ]]; then
  echo "ERROR: Expected game binary not found at $OUT_DIR/Game" >&2
  exit 1
fi

chmod +x "$OUT_DIR/Game"

if [[ -f "$OUT_DIR/Launcher" ]]; then
  chmod +x "$OUT_DIR/Launcher"
fi

echo "Published Linux build to: $OUT_DIR"