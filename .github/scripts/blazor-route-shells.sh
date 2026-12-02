#!/usr/bin/env bash
# GitHub Pages only honours the 404.html at the site root, and that one belongs to the docs. So a sample published under
# /samples/<library>/ can't use the usual "copy index.html to 404.html" SPA fallback: a deep link (or a docs page that
# embeds /samples/<library>/kanban) would get the docs' 404. Instead, write a copy of index.html at every static
# route the sample declares (@page "/kanban" -> kanban/index.html). The base href is absolute, so each copy boots the
# app, and Blazor's router then reads the real URL. Routes with parameters ({id}) can't be pre-created.
# Usage: blazor-route-shells.sh <published wwwroot> <sample project dir>
set -euo pipefail

wwwroot="${1:?usage: blazor-route-shells.sh <wwwroot> <sample dir>}"
sample="${2:?usage: blazor-route-shells.sh <wwwroot> <sample dir>}"
[ -f "$wwwroot/index.html" ] || { echo "::error::$wwwroot/index.html not found"; exit 1; }

routes=$(grep -rhoE '@page[[:space:]]+"/[^"{]*"' --include='*.razor' "$sample" \
  | sed -E 's/@page[[:space:]]+"\/?([^"]*)"/\1/' | sed -E 's#/+$##' | grep -v '^$' | sort -u || true)

count=0
for route in $routes; do
  if [ ! -e "$wwwroot/$route/index.html" ]; then
    mkdir -p "$wwwroot/$route"
    cp "$wwwroot/index.html" "$wwwroot/$route/index.html"
    count=$((count + 1))
  fi
done
echo "Wrote $count route shell(s) under $wwwroot"
