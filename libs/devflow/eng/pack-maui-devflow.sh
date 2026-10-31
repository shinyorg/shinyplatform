#!/usr/bin/env bash
# Packs the DevFlow plugin packages from a local dotnet/maui-labs checkout into artifacts/feed.
#
# Microsoft.Maui.DevFlow.Extensibility is not on nuget.org yet (dotnet/maui-labs#782), so this repo
# builds against packages packed from that branch. Run this once, and again after the branch changes.
#
#   eng/pack-maui-devflow.sh [path-to-maui-labs]      (default: ../maui-labs)
#
# Packs Extensibility (what the plugins reference), plus the agent and client the tests and the
# playground app use. Every pack gets the same 0.1.0-dev version, so the cached copies are removed
# from the NuGet global packages folder to make the next restore pick up the new bits.
set -euo pipefail

repo_root="$(cd "$(dirname "${BASH_SOURCE[0]}")/.." && pwd)"
maui_labs="$(cd "${1:-$repo_root/../maui-labs}" && pwd)"
feed="$repo_root/artifacts/feed"

projects=(
  Microsoft.Maui.DevFlow.Extensibility
  Microsoft.Maui.DevFlow.Logging
  Microsoft.Maui.DevFlow.Agent.Abstractions
  Microsoft.Maui.DevFlow.Client
)
if [[ "${PACK_MAUI_AGENT:-0}" == "1" ]]; then
  projects+=(Microsoft.Maui.DevFlow.Agent.Core Microsoft.Maui.DevFlow.Agent)
fi

mkdir -p "$feed"
for project in "${projects[@]}"; do
  echo "Packing $project"
  dotnet pack "$maui_labs/src/DevFlow/$project" -c Release -o "$feed" -p:PackDriverNuGet=true -nologo -v:q
done

packages="${NUGET_PACKAGES:-$HOME/.nuget/packages}"
for project in "${projects[@]}"; do
  rm -rf "$packages/$(echo "$project" | tr '[:upper:]' '[:lower:]')/0.1.0-dev"
done

echo "Packages in $feed:"
ls "$feed"
