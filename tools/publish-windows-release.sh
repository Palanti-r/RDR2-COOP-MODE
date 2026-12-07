#!/usr/bin/env bash
# Run from the checked-out, tested commit after downloading its raw ZIP artifact.
set -euo pipefail

version="$(cat VERSION)"
tag="v$version"
package=RDR2-Coop-Settings.zip
notes="$RUNNER_TEMP/windows-release-notes.md"
python3 tools/windows_release.py notes > "$notes"
actual="$(unzip -p "release-assets/$package" RDR2-Coop/VERSION.txt | tr -d '\r')"
[[ "$actual" == "$version" ]] || { echo "Packaged version '$actual' differs from VERSION '$version'"; exit 1; }
(cd release-assets && sha256sum "$package" > SHA256SUMS.txt)

# Bind the tag to the exact commit that produced the tested artifact, even if
# master advanced during the Windows test. Never move an existing tag.
remote="$(git ls-remote origin "refs/tags/$tag")"
if [[ -z "$remote" ]]; then
  gh api --method POST "repos/$GITHUB_REPOSITORY/git/refs" -f "ref=refs/tags/$tag" -f "sha=$GITHUB_SHA" > /dev/null
fi
git fetch --quiet --no-tags origin "refs/tags/$tag"
target="$(git rev-parse 'FETCH_HEAD^{commit}')"
[[ "$target" == "$GITHUB_SHA" ]] || { echo "$tag points to a different commit ($target)"; exit 1; }

if draft="$(gh release view "$tag" --repo "$GITHUB_REPOSITORY" --json isDraft --jq '.isDraft')"; then
  if [[ "$draft" == false ]]; then
    assets="$(gh release view "$tag" --repo "$GITHUB_REPOSITORY" --json assets --jq '.assets[].name')"
    for name in "$package" SHA256SUMS.txt; do
      grep -Fxq "$name" <<< "$assets" || { echo "Published release $tag is missing $name"; exit 1; }
    done
    echo "$tag is already published."
    exit 0
  fi
else
  gh release create "$tag" --repo "$GITHUB_REPOSITORY" --verify-tag --draft \
    --title "RDR2 Co-op $version" --notes-file "$notes"
fi

# A retry can complete a draft left by an interrupted upload.
gh release upload "$tag" "release-assets/$package" release-assets/SHA256SUMS.txt --repo "$GITHUB_REPOSITORY" --clobber
gh release edit "$tag" --repo "$GITHUB_REPOSITORY" --draft=false
