#!/usr/bin/env bash
# Smoke tests of the screens, headless and without touching the real saves.
# Usage: PHARAOH_DIR=/path/to/Pharaoh tests/smoke/run.sh
set -uo pipefail
cd "$(dirname "$0")/../.."
: "${PHARAOH_DIR:?set it to the Pharaoh install folder}"
export PHARAOH_DIR

tmp=$(mktemp -d)
trap 'rm -rf "$tmp"' EXIT

# Each test has its own data folder, so they can run together.
for script in tests/smoke/*.gd; do
	name=$(basename "$script" .gd)
	user_dir="$tmp/$name/godot/app_userdata/pharaoh"
	mkdir -p "$user_dir"
	case $name in
	choose_game_folder) ;; # the test itself chooses the folder
	missing_texts)
		mkdir "$tmp/data_only" && ln -s "$PHARAOH_DIR/Data" "$tmp/data_only/Data"
		printf %s "$tmp/data_only" >"$user_dir/game_folder.txt" ;;
	*) printf %s "$PHARAOH_DIR" >"$user_dir/game_folder.txt" ;;
	esac
	(
		XDG_DATA_HOME="$tmp/$name" timeout 60 godot --headless --resolution 1024x768 --path . -s "$script" >"$tmp/$name.log" 2>&1
		echo "exit $?" >>"$tmp/$name.log"
	) &
done
wait

status=0
for log in "$tmp"/*.log; do
	echo "== $(basename "$log" .log)"
	grep -E '^(ok|FAIL)|ERROR|Exception' "$log"
	if grep -qE '^FAIL|ERROR|Exception' "$log"; then
		status=1
		grep -A25 -E '^FAIL|ERROR|Exception' "$log" | sed 's/^/   | /' # with the whole stack
	fi
	grep -qE '^ok' "$log" && grep -qx 'exit 0' "$log" || status=1
done
exit $status
