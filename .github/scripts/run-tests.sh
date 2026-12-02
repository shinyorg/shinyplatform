#!/usr/bin/env bash
# Builds and runs xunit v3 test projects as executables.
#
# xunit.v3 4 runs on Microsoft.Testing.Platform 2, which dropped the VSTest bridge, and without a global.json opt-in
# `dotnet test` only speaks VSTest. So each test project is built and its test assembly is run directly
# (`dotnet exec`). Not `dotnet run`: for a project on the Aspire AppHost SDK, `dotnet run` starts the Aspire app
# instead of the tests. Every project runs even when an earlier one fails; the script exits non-zero if any did.
# Projects on the Microsoft.Testing.Platform runner write their results (trx, when asked for) to
# <project>/TestResults; projects on xunit's own runner take xunit's options (-trx <file>, -trait- ...).
#
# usage: run-tests.sh <project-or-folder>... [-- <dotnet build options>] [--- <test options>]
#   run-tests.sh tests -- -c Release --- --report-trx
#   run-tests.sh tests/Foo.Tests/Foo.Tests.csproj -- -c Release -p:Version=1.2.3
# A folder means every *.csproj below it. (Empty arrays use the ${a[@]+...} form: bash 3.2 on macOS treats them as
# unset.)
set -uo pipefail

targets=()
build_args=()
test_args=()
mode=targets
for a in "$@"; do
  if [ "$a" = "--" ]; then
    mode=build
  elif [ "$a" = "---" ]; then
    mode=test
  elif [ "$mode" = targets ]; then
    targets+=("$a")
  elif [ "$mode" = build ]; then
    build_args+=("$a")
  else
    test_args+=("$a")
  fi
done

projects=()
for t in ${targets[@]+"${targets[@]}"}; do
  if [ -d "$t" ]; then
    while IFS= read -r p; do projects+=("$p"); done < <(find "$t" -name '*.csproj' | sort)
  else
    projects+=("$t")
  fi
done

if [ ${#projects[@]} -eq 0 ]; then
  echo "::error::no test projects found in: $*"
  exit 1
fi

# prints "<TargetPath>|<UseMicrosoftTestingPlatformRunner>" from `dotnet build -getProperty` JSON
read_props() {
  python3 -c 'import json,sys; p=json.load(sys.stdin)["Properties"]; print(p["TargetPath"] + "|" + p.get("UseMicrosoftTestingPlatformRunner", ""))'
}

failed=()
for p in "${projects[@]}"; do
  dir=$(cd "$(dirname "$p")" && pwd)
  echo "::group::$p"
  # with -getProperty, a successful build prints only the properties; a failed one prints its errors
  if out=$(dotnet build "$p" -nologo ${build_args[@]+"${build_args[@]}"} -getProperty:TargetPath -getProperty:UseMicrosoftTestingPlatformRunner); then
    props=$(echo "$out" | read_props)
    dll=${props%%|*}
    results=()
    if [ "${props##*|}" = "true" ]; then
      results=(--results-directory "$dir/TestResults")
    fi
    if ! (cd "$dir" && dotnet exec "$dll" ${results[@]+"${results[@]}"} ${test_args[@]+"${test_args[@]}"}); then
      failed+=("$p")
    fi
  else
    echo "$out"
    failed+=("$p")
  fi
  echo "::endgroup::"
done

if [ ${#failed[@]} -gt 0 ]; then
  for p in "${failed[@]}"; do echo "::error::tests failed: $p"; done
  exit 1
fi
echo "All ${#projects[@]} test project(s) passed."
