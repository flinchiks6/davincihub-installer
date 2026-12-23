#!/usr/bin/env bash
# Builds a self-contained package in dist/.
# Usage: scripts/package.sh linux-x64|win-x64
set -euo pipefail
cd "$(dirname "$0")/.."

rid=${1:-}
case $rid in
  linux-x64) tools=linux ;;
  win-x64) tools=win ;;
  *) echo "Usage: $0 linux-x64|win-x64" >&2; exit 2 ;;
esac

version=$(sed -n 's:.*<Version>\(.*\)</Version>.*:\1:p' Directory.Build.props)
name=DavinciHUB-Installer-$version-$rid
stage=out/package/$name

scripts/platform-tools.sh "$tools"
rm -rf "$stage"
dotnet publish src/DavinciHub.App -c Release -r "$rid" --self-contained -o "$stage" -nologo -v quiet \
  -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true

mkdir "$stage/platform-tools"
cp -r "platform-tools/$tools/." "$stage/platform-tools/"
rm "$stage/platform-tools/.version"
cp README.md README.en.md CHANGELOG.md THIRD-PARTY.md "$stage/"
cp -r licenses "$stage/"

mkdir -p dist
if [[ $rid == linux-x64 ]]; then
  cp packaging/51-davincihub.rules "$stage/"
  chmod 755 "$stage/DavinciHUB-Installer" "$stage"/platform-tools/{adb,fastboot}
  tar -czf "dist/$name.tar.gz" --owner=0 --group=0 -C out/package "$name"
  echo "dist/$name.tar.gz"
else
  rm -f "dist/$name.zip"
  if command -v zip >/dev/null; then (cd out/package && zip -qr "../../dist/$name.zip" "$name"); else (cd out/package && 7z a -tzip "../../dist/$name.zip" "$name" >/dev/null); fi
  echo "dist/$name.zip"
fi
