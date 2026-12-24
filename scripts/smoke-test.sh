#!/usr/bin/env bash
# Unpacks a finished package and checks that this very executable works on the current system.
# Usage: scripts/smoke-test.sh dist/DavinciHUB-Installer-<version>-<rid>.<tar.gz|zip>
set -euo pipefail
cd "$(dirname "$0")/.."

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
work=out/smoke
rm -rf "$work"
mkdir -p "$work"
case $1 in
  *.tar.gz) tar -xzf "$1" -C "$work" ;;
  *.zip) if command -v unzip >/dev/null; then unzip -q "$1" -d "$work"; else 7z x -y -o"$work" "$1" >/dev/null; fi ;;
esac
app=$(ls "$work"/*/DavinciHUB-Installer*)
export DAVINCIHUB_DATA_DIR=$work/data

run() {
  local code=0
  rm -f "$work/result.txt"
  "$app" "$@" --output "$work/result.txt" || code=$?
  cat "$work/result.txt"
  return $code
}

echo "== version"
[[ $(run --version | tr -d '\r') == "$version" ]] || { echo "The executable reports another version" >&2; exit 1; }
echo "== self-check"
report=$(run --self-check --online)
echo "$report"
for tag in ubuntu-gnome- arch-davinci-; do
  grep -q "release: $tag" <<<"$report" || { echo "The $tag release was not found" >&2; exit 1; }
done
grep -Eq "fastboot: .*smoke.*platform-tools" <<<"$report" || { echo "The bundled fastboot is not used" >&2; exit 1; }

echo "== window"
rm -rf "$work/data"
if [[ $OSTYPE == linux* ]]; then xvfb-run -a -s "-screen 0 1280x900x24" "$app" & else "$app" & fi
pid=$!
sleep 15
kill -0 "$pid" 2>/dev/null || { echo "The application closed by itself" >&2; exit 1; }
if [[ $OSTYPE == linux* ]]; then pkill -f "$app"; else taskkill //F //IM DavinciHUB-Installer.exe >/dev/null; fi
wait "$pid" 2>/dev/null || true
log=$(cat "$work"/data/logs/*.txt)
echo "$log"
grep -q "ubuntu-gnome-" <<<"$log" || { echo "The window did not load the releases" >&2; exit 1; }
if grep -q "  ERROR  " <<<"$log"; then echo "There are errors in the log" >&2; exit 1; fi
echo "== ok"
