#!/usr/bin/env bash
# Turns the exported Linux game into an AppImage.
# Usage: APPIMAGETOOL=/path/to/appimagetool packaging/appimage.sh <folder of the exported game> <output.AppImage>
set -euo pipefail
game=$(realpath "$1") output=$(realpath -m "$2") here=$(dirname "$(realpath "$0")")

dir=$(mktemp -d)
trap 'rm -rf "$dir"' EXIT
mkdir -p "$dir/usr/bin"
cp -r "$game/." "$dir/usr/bin/"
chmod +x "$dir/usr/bin/pharaoh"
cp "$here/pharaoh.desktop" "$here/pharaoh.svg" "$dir/"
ln -s pharaoh.svg "$dir/.DirIcon"
ln -s usr/bin/pharaoh "$dir/AppRun"

# Without FUSE, as in the machines that build it.
ARCH=x86_64 "${APPIMAGETOOL:-appimagetool}" --appimage-extract-and-run "$dir" "$output"
