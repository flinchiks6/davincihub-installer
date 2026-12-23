#!/usr/bin/env bash
# Downloads the pinned official Android Platform Tools into platform-tools/<linux|win>.
# Usage: scripts/platform-tools.sh linux|win
set -euo pipefail
cd "$(dirname "$0")/.."

VERSION=r37.0.3
case ${1:-} in
  linux) SHA256=214548146cadb2ca3508143d8a1d4be4c59de5bb837253e3ede89ed74cf450d1 ;;
  win)   SHA256=89d108360a3bf2924d3bea837239edaccc22fd6ff5befd3787c4348a9fe4f09d ;;
  *) echo "Usage: $0 linux|win" >&2; exit 2 ;;
esac

target=platform-tools/$1
[[ -f $target/.version && $(<"$target/.version") == "$VERSION" ]] && exit 0

temp=$(mktemp -d)
trap 'rm -rf "$temp"' EXIT
curl -sSfL --retry 5 --retry-all-errors -o "$temp/tools.zip" "https://dl.google.com/android/repository/platform-tools_$VERSION-$1.zip"
echo "$SHA256  $temp/tools.zip" | sha256sum -c - >/dev/null || { echo "The checksum of platform-tools does not match" >&2; exit 1; }
if command -v unzip >/dev/null; then unzip -q "$temp/tools.zip" -d "$temp"; else 7z x -y -o"$temp" "$temp/tools.zip" >/dev/null; fi

rm -rf "$target"
mkdir -p "$target"
# Only what the application uses. NOTICE.txt contains the licences and has to accompany the files.
for file in adb fastboot lib64 adb.exe fastboot.exe AdbWinApi.dll AdbWinUsbApi.dll NOTICE.txt; do
  if [[ -e $temp/platform-tools/$file ]]; then cp -r "$temp/platform-tools/$file" "$target/"; fi
done
echo "$VERSION" > "$target/.version"
