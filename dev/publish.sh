#!/bin/bash
# Run by .github/workflows/publish.yml. "check" as an argument: everything but the publishing.
set -euo pipefail
stop() { echo "::error::$1"; exit 1; }
V=$(sed -n 's/^VERSION=//p' build.sh); [[ $V =~ ^[0-9]+\.[0-9]+$ ]] || stop "No version in build.sh"
tags=$(gh api --paginate "repos/$GH_REPO/releases?per_page=100" --jq '.[].tag_name')
if [ "${1:-}" != check ] && grep -qxF "v$V" <<< "$tags"; then stop "Version $V is already published. There is nothing new."; fi
run=$(gh api "repos/$GH_REPO/actions/artifacts?name=release-$V&per_page=100" --jq '[.artifacts[]|select(.expired|not)|select(.workflow_run.head_branch=="claude/windows-build" and .workflow_run.head_repository_id==.workflow_run.repository_id)]|sort_by(.created_at)|last|.workflow_run.id // empty')
[ -n "$run" ] || stop "There is no tested installer of version $V yet."
[ "$(gh api "repos/$GH_REPO/actions/runs/$run" --jq .conclusion)" = success ] || stop "The tests of version $V have not passed."
d=$(mktemp -d); gh run download "$run" -n "release-$V" -D "$d"
files=(); for f in GoogleSapi-Setup-$V.exe GoogleSapi-$V.zip notes.md commit.txt; do p=$(find "$d" -type f -name "$f"); [ -s "$p" ] || stop "$f is missing in the build."; files+=("$p"); done
commit=$(tr -dc 0-9a-f < "${files[3]}"); git merge-base --is-ancestor "$commit" HEAD || stop "The installer was built from code that is not in main."
[ "$(git show "$commit:build.sh" | sed -n 's/^VERSION=//p')" = "$V" ] || stop "The installer is of another version."
echo "Version $V, run $run, commit $commit"
[ "${1:-}" = check ] && exit 0
gh release create "v$V" "${files[0]}" "${files[1]}" --target "$commit" --title "SAPI Link for Google TTS $V" --notes-file "${files[2]}" --latest
