#!/bin/bash
set -uo pipefail
ROOT=$(cd "$(dirname "$0")/.." && pwd)
cd "$ROOT"
LOG=$ROOT/build.log
rm -f "$LOG"
${UNITY_EDITOR:-unity-editor}/Unity -batchmode -nographics -quit -silent-crashes \
  -projectPath "$ROOT" \
  -executeMethod dance_lab_build.Run -logFile "$LOG" >/dev/null 2>&1
echo "CS_ERRORS=$(grep -c 'error CS' "$LOG" 2>/dev/null)"
grep -E 'BUILD_OK|BUILD_FAILED' "$LOG" | tail -3
grep 'error CS' "$LOG" | head -20
