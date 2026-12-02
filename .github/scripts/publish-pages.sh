#!/usr/bin/env bash
# Replaces one folder of the gh-pages branch with the files in $SITE and pushes.
#   SITE   folder holding the built site
#   DEST   '' for the docs site at the root (everything except samples/), or samples/<library>
#   REPO, GH_TOKEN, SHA, WORK   set by _pages-publish.yml
set -euo pipefail

: "${SITE:?}" "${REPO:?}" "${GH_TOKEN:?}" "${SHA:?}" "${WORK:?}"
DEST="${DEST:-}"
DEST="${DEST#/}"; DEST="${DEST%/}"
remote="https://x-access-token:${GH_TOKEN}@github.com/${REPO}.git"

case "$DEST" in
  ""|samples/*) ;;
  *) echo "::error::destination must be '' (docs) or samples/<library>, not '$DEST'"; exit 1 ;;
esac

if git ls-remote --exit-code --heads "$remote" gh-pages >/dev/null 2>&1; then
  git clone --quiet --depth 1 --branch gh-pages "$remote" "$WORK"
else
  echo "gh-pages does not exist yet - creating it"
  git init --quiet -b gh-pages "$WORK"
  git -C "$WORK" remote add origin "$remote"
fi

if [ -z "$DEST" ]; then
  # the docs own the root; samples/, the custom domain file and the Jekyll opt-out are left alone
  rsync -a --delete \
    --exclude '/.git/' --exclude '/samples/' --exclude '/CNAME' --exclude '/.nojekyll' \
    "$SITE/" "$WORK/"
else
  mkdir -p "$WORK/$DEST"
  rsync -a --delete "$SITE/" "$WORK/$DEST/"
fi
touch "$WORK/.nojekyll"

cd "$WORK"
git config user.name "github-actions[bot]"
git config user.email "github-actions[bot]@users.noreply.github.com"
git add -A
if git diff --cached --quiet; then
  echo "gh-pages already has this content."
  exit 0
fi
git commit --quiet -m "Publish ${DEST:-docs} from ${SHA::12}"
git push --quiet origin HEAD:gh-pages
echo "Published ${DEST:-docs (root)}."
