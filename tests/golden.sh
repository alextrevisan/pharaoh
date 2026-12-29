#!/usr/bin/env bash
# Compares the simulation of this checkout with that of another commit, each with its own tests/Golden.
# Usage: PHARAOH_DIR=/path/to/Pharaoh tests/golden.sh same|time <base>
#   same  the saved games and the events of some cities after 6 months are identical
#   time  no step of those cities takes more than 5% longer
# PHARAOH_SAVES may be a folder with saved games to use too. It is only read.
set -uo pipefail
missions=(m0 m4 m9 m14 m19 m25 m30)
timed_missions=(m0 m9 m25)
months=6 rounds=5 timed_saves=3 tolerance=5 # percent

die() {
	echo "golden.sh: $*" >&2
	exit 1
}

[[ $# == 2 && ($1 == same || $1 == time) ]] || die "usage: tests/golden.sh same|time <base>"
mode=$1 base=$2
: "${PHARAOH_DIR:?set it to the Pharaoh install folder}"
game=$(realpath -e "$PHARAOH_DIR") || die "no folder $PHARAOH_DIR"
saves_folder=
if [[ -n ${PHARAOH_SAVES-} ]]; then
	saves_folder=$(realpath -e "$PHARAOH_SAVES") || die "no folder $PHARAOH_SAVES"
fi
cd "$(dirname "$0")/.."
git rev-parse --verify --quiet "$base^{commit}" >/dev/null || die "unknown commit $base"
git cat-file -e "$base:tests/Golden/Program.cs" 2>/dev/null || die "$base has no tests/Golden"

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

# Both are built away from the checkout, which stays as it is.
mkdir "$tmp/base" "$tmp/new" "$tmp/saves"
git archive "$base" | tar -x -C "$tmp/base" || die "cannot export $base"
git ls-files -z --cached --others --exclude-standard |
	while IFS= read -r -d '' file; do if [[ -e $file ]]; then printf '%s\0' "$file"; fi; done |
	tar --null -T - -cf - | tar -x -C "$tmp/new" || die "cannot copy the checkout"

declare -A builds
for version in base new; do
	dotnet build "$tmp/$version/tests/Golden" -c Release -o "$tmp/bin-$version" --nologo -v quiet >"$tmp/build-$version.log" 2>&1 &
	builds[$version]=$!
done
for version in base new; do
	wait "${builds[$version]}" || { cat "$tmp/build-$version.log"; die "the $version version does not build"; }
done

# Links with names that are unique, as saves of different families may share one.
saves=()
if [[ -n $saves_folder ]]; then
	# To a file first, so that a folder that cannot be read does not just leave its saves out.
	find -L "$saves_folder" -type f -iname '*.sav' -print0 | sort -z >"$tmp/found" || die "cannot read all of $saves_folder"
	while IFS= read -r -d '' file; do
		name=${file#"$saves_folder"/}
		name=${name%.*}
		link="$tmp/saves/${name//\//__}.sav"
		ln -s "$file" "$link" || die "two saves are named $name"
		saves+=("$link")
	done <"$tmp/found"
	((${#saves[@]})) || die "no .sav in $saves_folder"
fi

same() {
	local cities=("${missions[@]}" "${saves[@]}") version failed=0
	local -A runs
	for version in base new; do
		dotnet "$tmp/bin-$version/Golden.dll" run "$game" "$tmp/out-$version" $months "${cities[@]}" &
		runs[$version]=$!
	done
	for version in base new; do
		wait "${runs[$version]}" || { echo "Cities failed to run in the $version version." && failed=1; }
	done
	((failed == 0)) || return 1

	if ! diff -rq "$tmp/out-base" "$tmp/out-new" >"$tmp/diff"; then
		echo "DIFFERENT"
		sed "s|$tmp/||g" "$tmp/diff"
		return 1
	fi
	# Two empty outputs are also identical.
	local files=("$tmp/out-new"/*)
	((${#files[@]} == 2 * ${#cities[@]})) || { echo "Expected 2 files for each of ${#cities[@]} cities, got ${#files[@]}." && return 1; }
	echo "SAME (${#cities[@]} cities)"
}

# Without compiling again while it runs and always on the same core, the times of the same code stay about 1% apart,
# and not tens of percents.
# That is also without dynamic PGO, which the game has, so these times only serve to compare.
steady=(env DOTNET_TieredCompilation=0)
if command -v taskset >/dev/null && core=$(cat "/sys/devices/system/cpu/cpu$(($(nproc) - 1))/topology/thread_siblings_list" 2>/dev/null); then
	steady+=(taskset -c "$core")
fi

# The median of the rounds for one city.
median() {
	awk -v city="$2" '{ took = $NF; sub(/ [^ ]*$/, "") } $0 == city { print took }' "$1" | sort -g | sed -n "$(((rounds + 1) / 2))p"
}

timing() {
	local cities=("${timed_missions[@]}") round version city name before after failed=0
	if [[ -n $saves_folder ]]; then
		mapfile -t cities < <(find -L "$tmp/saves" -type f -printf '%s %p\n' | sort -k1,1nr -k2 | head -n $timed_saves | cut -d' ' -f2-)
	fi
	for ((round = 1; round <= rounds; round++)); do
		for version in base new; do
			"${steady[@]}" dotnet "$tmp/bin-$version/Golden.dll" time "$game" "${cities[@]}" >>"$tmp/time-$version" || { echo "Cities failed to run in the $version version." && return 1; }
		done
	done

	echo "microseconds per step, median of $rounds rounds"
	for city in "${cities[@]}"; do
		name=$(basename "$city" .sav)
		before=$(median "$tmp/time-base" "$name")
		after=$(median "$tmp/time-new" "$name")
		[[ -n $before && -n $after ]] || { echo "no time for $name" && return 1; }
		awk -v name="$name" -v before="$before" -v after="$after" -v tolerance=$tolerance 'BEGIN {
			change = 100 * (after / before - 1)
			slower = change > tolerance
			printf "%s: base %.1f, new %.1f, %+.1f%%%s\n", name, before, after, change, slower ? " SLOWER" : ""
			exit slower
		}' || failed=1
	done
	return $failed
}

if [[ $mode == same ]]; then same; else timing; fi
