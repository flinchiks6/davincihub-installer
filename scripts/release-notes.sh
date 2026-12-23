#!/usr/bin/env bash
# Prints the section of CHANGELOG.md for a version; fails when it is missing.
# Usage: scripts/release-notes.sh 1.0.0
set -euo pipefail
cd "$(dirname "$0")/.."
notes=$(awk -v heading="## $1" '$0 == heading || index($0, heading " ") == 1 { on = 1; next } /^## / { on = 0 } on' CHANGELOG.md)
[[ -n ${notes//[[:space:]]/} ]] || { echo "CHANGELOG.md has no section \"## $1\"" >&2; exit 1; }
echo "$notes"
