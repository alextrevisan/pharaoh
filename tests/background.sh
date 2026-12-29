# Sourced by check.sh and golden.sh, to stop what they left in the background when they end or are interrupted.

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
	local job all=()
	for job in $(jobs -p); do
		all+=($(tree "$job"))
	done
	((${#all[@]} == 0)) || kill "${all[@]}" 2>/dev/null
	wait
}
