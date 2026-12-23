#!/usr/bin/env bash
# Runs all tests, including those that use the official fastboot against an emulated bootloader.
# On GitHub Actions the reasons of failed tests are also shown on the run page and in the pull request.
set -euo pipefail
cd "$(dirname "$0")/.."

case $OSTYPE in linux*) tools=linux ;; *) tools=win ;; esac
scripts/platform-tools.sh "$tools"
if command -v cygpath >/dev/null; then root=$(cygpath -m "$PWD"); else root=$PWD; fi
export DAVINCIHUB_TEST_TOOLS=$root/platform-tools/$tools

mkdir -p out
code=0
dotnet test DavinciHub.slnx -c Release -nologo --blame-hang-timeout 5m --logger 'console;verbosity=normal' "$@" > out/test.log 2>&1 || code=$?
cat out/test.log
if [[ $code != 0 && -n ${GITHUB_ACTIONS:-} ]]; then
  message=$(awk '/^  (Passed|Skipped) /{show=0} /^  Failed /{show=1} show' out/test.log | head -c 3500)
  [[ -n $message ]] || message=$(tail -n 30 out/test.log)
  message=${message//$'\r'/}; message=${message//'%'/%25}
  echo "::error title=Tests failed::${message//$'\n'/%0A}"
fi
exit $code
