#!/usr/bin/env bash
# Run from the checked-out, tested commit after downloading its raw ZIP artifact.
set -euo pipefail

version="$(cat VERSION)"
tag="v$version"
package=RDR2-COOP.zip
notes="$RUNNER_TEMP/windows-release-notes.md"
python3 tools/windows_release.py notes > "$notes"
actual="$(unzip -p "release-assets/$package" RDR2-Coop/VERSION.txt | tr -d '\r')"
[[ "$actual" == "$version" ]] || { echo "Packaged version '$actual' differs from VERSION '$version'"; exit 1; }
# Preserve the tested artifact byte-for-byte for new clients. v1.0.2
# requires the old filename and a framework startup declaration in the ZIP.
players=RDR2-COOP-Players.zip
(
  mkdir -p release-assets/publish
  cd release-assets/publish
  cp "../$package" "$players"
  python3 - "$players" "$package" <<'PYTHON'
import shutil
import sys
import zipfile
players, legacy = sys.argv[1:]
config = "RDR2-Coop/RDR2-COOP.exe.config"
with zipfile.ZipFile(players) as archive:
    if config in archive.namelist():
        raise SystemExit("Unexpected legacy config in the player artifact")
shutil.copyfile(players, legacy)
with zipfile.ZipFile(legacy, "a") as archive:
    archive.writestr(config, '<configuration><startup><supportedRuntime version="v4.0" sku=".NETFramework,Version=v4.8" /></startup></configuration>')
PYTHON
  sha256sum "$players" "$package" > SHA256SUMS.txt
)

# Bind the tag to the exact commit that produced the tested artifact, even if
# master advanced during the Windows test. Never move an existing tag.
remote="$(git ls-remote origin "refs/tags/$tag")"
if [[ -z "$remote" ]]; then
  gh api --method POST "repos/$GITHUB_REPOSITORY/git/refs" -f "ref=refs/tags/$tag" -f "sha=$GITHUB_SHA" > /dev/null
fi
git fetch --quiet --no-tags origin "refs/tags/$tag"
target="$(git rev-parse 'FETCH_HEAD^{commit}')"
# A tagged release may subsequently be squash-merged. Only recognize an
# already-public release with identical sources. Never upload from that merge.
draft="$(gh release view "$tag" --repo "$GITHUB_REPOSITORY" --json isDraft --jq '.isDraft' || true)"
if [[ "$draft" == false ]]; then
  git diff --quiet "$target" "$GITHUB_SHA" -- || { echo "$tag points to a different commit ($target)"; exit 1; }
  assets="$(gh release view "$tag" --repo "$GITHUB_REPOSITORY" --json assets --jq '.assets[].name')"
  for name in "$package" "$players" SHA256SUMS.txt; do
    grep -Fxq "$name" <<< "$assets" || { echo "Published release $tag is missing $name"; exit 1; }
  done
  echo "$tag is already published."
  exit 0
fi
[[ "$target" == "$GITHUB_SHA" ]] || { echo "$tag points to a different commit ($target)"; exit 1; }
if [[ "$draft" != true ]]; then
  gh release create "$tag" --repo "$GITHUB_REPOSITORY" --verify-tag --draft \
    --title "RDR2 Co-op $version" --notes-file "$notes"
fi

# A retry can complete a draft left by an interrupted upload.
gh release upload "$tag" "release-assets/publish/$players" "release-assets/publish/$package" release-assets/publish/SHA256SUMS.txt --repo "$GITHUB_REPOSITORY" --clobber
gh release edit "$tag" --repo "$GITHUB_REPOSITORY" --draft=false
