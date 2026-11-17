#!/bin/bash
set -uo pipefail
cd "$(cd "$(dirname "$0")/.." && pwd)"
export DANCE_ROUTINE_ID=1004_1st
export DANCE_SHOT_INTERVAL=0.016
export DANCE_SHOT_COUNT=900
export DANCE_SHOT_WIDTH=960
export DANCE_SHOT_HEIGHT=540
export WIN_W=960
export WIN_H=540
export DANCE_PLACEMENT=authored
bash ./dance_wine_run.sh ens16 30 900 official 0 30
