#!/usr/bin/env bash
# Smoke tests of the screens, headless and without touching the real saves.
set -uo pipefail
cd "$(dirname "$0")/../.."
XDG_DATA_HOME=$(mktemp -d)
export XDG_DATA_HOME
trap 'rm -rf "$XDG_DATA_HOME"' EXIT

status=0
for script in tests/smoke/*.gd; do
	log=$(timeout 60 godot --headless --path . -s "$script" 2>&1) || status=1
	grep -E '^(ok|FAIL)|ERROR|Exception' <<<"$log"
	grep -qE '^FAIL|ERROR|Exception' <<<"$log" && status=1
	grep -qE '^ok' <<<"$log" || status=1
done
exit $status
