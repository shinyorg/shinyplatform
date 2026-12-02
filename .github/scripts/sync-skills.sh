#!/usr/bin/env bash
# Copies libs/<library>/skills/<skill>/ (or SKILLS/) into skills/plugins/shiny/skills/<skill>/.
# Usage: .github/scripts/sync-skills.sh <library>     (run from the repo root)
set -euo pipefail

library="${1:?usage: sync-skills.sh <library>}"
target="skills/plugins/shiny/skills"

if [ ! -d "libs/$library" ]; then
  echo "::error::libs/$library does not exist"; exit 1
fi
if [ ! -d "$target" ]; then
  echo "::error::$target does not exist - has the plugin been renamed?"; exit 1
fi

source_dir=$(find "libs/$library" -mindepth 1 -maxdepth 1 -type d -iname skills | head -1)
if [ -z "$source_dir" ]; then
  echo "::error::libs/$library has no skills/ folder - nothing to sync"; exit 1
fi

synced=0
while IFS= read -r skill_dir; do
  name=$(basename "$skill_dir")
  echo "Syncing $skill_dir -> $target/$name"
  rm -rf "${target:?}/$name"
  cp -R "$skill_dir" "$target/$name"
  synced=$((synced + 1))
done < <(find "$source_dir" -mindepth 1 -maxdepth 1 -type d | sort)

if [ "$synced" -eq 0 ]; then
  echo "::error::No skills found under $source_dir"; exit 1
fi
echo "Synced $synced skill(s) from libs/$library."
