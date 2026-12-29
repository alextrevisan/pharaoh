#!/usr/bin/env bash
# Everything that a change has to pass, compared with the commit that it started from.
# Usage: PHARAOH_DIR=/path/to/Pharaoh tests/check.sh <base>
# PHARAOH_SAVES may be a folder with saved games to compare too. See golden.sh.
set -uo pipefail
[[ $# == 1 ]] || { echo "usage: tests/check.sh <base>" >&2 && exit 2; }
base=$1
: "${PHARAOH_DIR:?set it to the Pharaoh install folder}"
# The paths may be relative to where this was called from.
PHARAOH_DIR=$(realpath -e "$PHARAOH_DIR") || exit 2
export PHARAOH_DIR
if [[ -n ${PHARAOH_SAVES-} ]]; then
	PHARAOH_SAVES=$(realpath -e "$PHARAOH_SAVES") || exit 2
	export PHARAOH_SAVES
fi
cd "$(dirname "$0")/.."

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
failed=()

# The smoke tests run the game as it was last built and imported.
screens() {
	dotnet build pharaoh.csproj --nologo -v quiet || return 1
	godot --headless --import --path . >"$tmp/import.log" 2>&1 || { cat "$tmp/import.log" && return 1; }
	tests/smoke/run.sh
}

echo "#### core tests and comparison of the simulation"
dotnet test tests/Core.Tests --nologo >"$tmp/core.log" 2>&1 &
core=$!
tests/golden.sh same "$base" >"$tmp/same.log" 2>&1 &
same=$!
wait $core || failed+=("core tests")
cat "$tmp/core.log"
wait $same || failed+=("golden.sh same")
cat "$tmp/same.log"

echo "#### smoke tests"
screens || failed+=("smoke tests")

# Alone, so that nothing else takes its time.
echo "#### time of each step"
tests/golden.sh time "$base" || failed+=("golden.sh time")

if ((${#failed[@]})); then
	printf 'FAILED: %s\n' "${failed[@]}"
	exit 1
fi
echo "ALL GOOD"
