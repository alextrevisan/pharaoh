# Sourced by check.sh, golden.sh and smoke/run.sh, to stop what they left in the background when they end or are
# interrupted.

# A process and all that it started, as dotnet test and dotnet build leave the work to others. The compiler server is
# left out, since other builds may be using it.
tree() {
	local child
	echo "$1"
	for child in $(pgrep -P "$1"); do
		[[ $(ps -o args= -p "$child") == *VBCSCompiler* ]] || tree "$child"
	done
}

stop_background() {
	local job running=($(jobs -pr)) all=()
	if command -v pgrep >/dev/null; then
		for job in "${running[@]}"; do
			all+=($(tree "$job"))
		done
	elif ((${#running[@]})); then
		echo "pgrep not found: only the background jobs are stopped, not what they started" >&2
		all=("${running[@]}")
	fi
	((${#all[@]} == 0)) || kill "${all[@]}" 2>/dev/null
	wait
}
