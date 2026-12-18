#!/usr/bin/env bash
# Publish the tested player artifact without changing the stable release channel.
set -euo pipefail
cd release-assets
package=RDR2-COOP.zip
version="$(unzip -p "$package" RDR2-Coop/VERSION.txt | tr -d '\r')"
[[ "$version" =~ ^[0-9]+\.[0-9]+\.[0-9]+$ && "$version" == "$(cat ../VERSION)" ]] ||
    { echo "Invalid player package version"; exit 1; }
[[ "$GITHUB_SHA" =~ ^[a-f0-9]{40}$ ]]
checksum="$(sha256sum "$package" | cut -d' ' -f1)"
printf '%s %s %s\n' "$version" "$GITHUB_SHA" "$checksum" > master-build.txt

tip="$(gh api "repos/$GITHUB_REPOSITORY/commits/master" --jq .sha)"
if [[ "$tip" != "$GITHUB_SHA" ]]; then
    echo "Skipping superseded master commit $GITHUB_SHA"
    exit 0
fi
tag=master-build
notes="Tested Windows development build from $GITHUB_SHA (v$version). Download the attached RDR2-COOP.zip. The source archives refer to the original channel tag."
if state="$(gh release view "$tag" --json isPrerelease,isDraft --jq '[.isPrerelease,.isDraft] | @csv')"; then
    [[ "$state" == true,false ]] || { echo "Refusing to overwrite a stable or draft release"; exit 1; }
    # Publish the checksum last. A client seeing mixed generations fails verification.
    gh release upload "$tag" "$package" --clobber
    gh release upload "$tag" master-build.txt --clobber
    gh release edit "$tag" --notes "$notes" --latest=false
else
    gh release create "$tag" "$package" master-build.txt --target "$GITHUB_SHA" \
        --prerelease --latest=false --title 'Latest tested master build' --notes "$notes"
fi
