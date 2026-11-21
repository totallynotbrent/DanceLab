#!/usr/bin/env bash
# Assemble dist/ flat: the built Windows player files beside the native
# UmaLauncher exe, matching the release zip layout exactly.
set -euo pipefail
ROOT="$(cd "$(dirname "$0")/.." && pwd)"
DEST="${DANCE_WIN_BUILD_DEST:-$ROOT/win_build/DanceLab-Windows-x64}"
LAUNCHER="$ROOT/Tools/UmaLauncher/release"
echo "packaging player from $DEST"
test -x "$DEST/DanceLab.exe" || { echo "no built player at $DEST; run the editor build first" >&2; exit 1; }
# a mono player cannot run once MonoBleedingEdge is gone (the "Failed to load
# mono" dialog); only the local wine rig may pack one, and only on purpose.
if ! test -f "$DEST/GameAssembly.dll"; then
  if [ "${DANCE_ALLOW_MONO_PACKAGE:-0}" = "1" ]; then
    echo "warning: packing a MONO build for local capture only (DANCE_ALLOW_MONO_PACKAGE=1)"
  else
    echo "refusing to package: $DEST has no GameAssembly.dll (not an il2cpp build)" >&2
    exit 1
  fi
fi
test -x "$LAUNCHER/UmaLauncher.exe" || { echo "no built launcher at $LAUNCHER; build Tools/UmaLauncher first" >&2; exit 1; }
test -f "$LAUNCHER/e_sqlite3.dll" || { echo "no e_sqlite3.dll at $LAUNCHER; republish the launcher with -r win-x64" >&2; exit 1; }
rm -rf "$ROOT/dist"
mkdir -p "$ROOT/dist"
cp -r "$DEST/." "$ROOT/dist/"
rm -rf "$ROOT/dist/project_BurstDebugInformation_DoNotShip"
if [ "${DANCE_ALLOW_MONO_PACKAGE:-0}" != "1" ]; then
  rm -rf "$ROOT/dist/MonoBleedingEdge"
fi
cp "$LAUNCHER/UmaLauncher.exe" "$ROOT/dist/"
cp "$LAUNCHER/e_sqlite3.dll" "$ROOT/dist/"
cp -r "$LAUNCHER/assets" "$ROOT/dist/assets"
cp -r "$LAUNCHER/lang" "$ROOT/dist/lang"
echo "dist ready: $ROOT/dist (run dist/UmaLauncher.exe)"
