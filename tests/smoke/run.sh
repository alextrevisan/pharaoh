#!/usr/bin/env bash
# Smoke tests of the screens, headless and without touching the real saves.
# Usage: PHARAOH_DIR=/path/to/Pharaoh tests/smoke/run.sh
# JOBS is how many scripts run at a time, 8 by default.
set -uo pipefail
: "${PHARAOH_DIR:?set it to the Pharaoh install folder}"
PHARAOH_DIR=$(realpath -e "$PHARAOH_DIR") || exit 2 # for the links to it, and it may be relative to where this was called from
export PHARAOH_DIR
cd "$(dirname "$0")/../.."
jobs_at_once=${JOBS:-8}
[[ $jobs_at_once =~ ^[1-9][0-9]{0,2}$ ]] || { echo "JOBS must be a number from 1 to 999, not '$jobs_at_once'" >&2 && exit 2; }

tmp=$(mktemp -d)
# What still runs in the background stops before its folder is removed.
. tests/background.sh
cleanup() {
	stop_background
	rm -rf "$tmp"
}
trap cleanup EXIT
trap 'exit 130' INT
trap 'exit 143' TERM

# Each test has its own data folder, so they can run together.
for script in tests/smoke/*.gd; do
	name=$(basename "$script" .gd)
	user_dir="$tmp/$name/pharaoh"
	mkdir -p "$user_dir"
	case $name in
	choose_game_folder) ;; # the test itself chooses the folder
	missing_texts)
		mkdir "$tmp/data_only" && ln -s "$PHARAOH_DIR/Data" "$tmp/data_only/Data"
		printf %s "$tmp/data_only" >"$user_dir/game_folder.txt" ;;
	families) # the families of the original would be listed too
		mkdir "$tmp/no_families"
		find "$PHARAOH_DIR" -mindepth 1 -maxdepth 1 ! -iname save -exec ln -s -t "$tmp/no_families" {} +
		printf %s "$tmp/no_families" >"$user_dir/game_folder.txt" ;;
	*) printf %s "$PHARAOH_DIR" >"$user_dir/game_folder.txt" ;;
	esac
	while running=($(jobs -pr)) && ((${#running[@]} >= jobs_at_once)); do
		wait -n
	done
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
