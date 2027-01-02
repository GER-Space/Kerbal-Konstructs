#!/usr/bin/env bash
#
# Kerbal Konstructs build script for Git Bash on Windows
#
# Builds KerbalKonstructs.sln with MSBuild (Visual Studio): KerbalKonstructs.dll and the CustomPreLaunchChecks.dll
# stand-in (src/CPLCStub, forwards CPLC to KK for mods built against the old separate mod), then copies the repository's
# GameData folder into the KSP GameData folder, overwriting the files there (nothing is deleted in KSP; the stand-in
# replaces the old GameData/CustomPreLaunchChecks/CustomPreLaunchChecks.dll). With --branch it first fetches a remote
# branch, switches to it and brings it up to date.
#
# Usage (from anywhere):
#   ./build.sh                                 Release build, then copy
#   ./build.sh -c Debug                        Debug build, then copy
#   ./build.sh --no-build                      only copy
#   ./build.sh --ksp-root "/d/KSP"             copy to another KSP installation
#   ./build.sh --ref-root "/d/KSP 1.12.5"      build against another KSP 1.12.5
#   ./build.sh -b feature/map-icons-mapnode    fetch origin/feature/map-icons-mapnode, switch to it, build, copy
#   ./build.sh -b Dev --remote upstream        the same with another remote
#   ./build.sh --pack-release                  Release build, then pack Kerbal-Konstructs-<version>.zip (not copied to KSP)
#   ./build.sh -b main --pack-release          the same from the newest state of origin/main
#   ./build.sh --cleanup-prs                   delete local and GitHub branches of merged pull requests (asks first)
#   ./build.sh --cleanup-prs --dry-run         only list them
#
# KSP folder: --ksp-root, else the KK_KSP_ROOT environment variable, else the test copy below (loads faster than the
# Steam install, /c/Steam/SteamApps/common/Kerbal Space Program). The general KSPRoot variable is not used: it may
# point at another installation.
#
# The DLLs are always built against KSP 1.12.5, so they run in 1.12.5 and in KSP Retooled, which adapts mods built for
# 1.12.5 when it loads them. A DLL built against Retooled would not load in 1.12.5. The 1.12.5 to build against:
# --ref-root, else the KK_REF_ROOT environment variable, else the KSP folder above, or the Steam install if the folder
# above is a Retooled.
#
# --pack-release takes the version from GameData/KerbalKonstructs/KerbalKonstructs.version and stops when
# AssemblyFileVersion or AssemblyInformationalVersion in src/Properties/AssemblyInfo.cs is a different one. The zip is
# written to the repository folder. It has the GameData files that are in git and the DLLs of the build, nothing else
# (no .pdb files, no files that only lie in the folder).

set -euo pipefail

ksp_root="${KK_KSP_ROOT:-/c/Git/Kerbal Space Program}"
ref_root="${KK_REF_ROOT:-}"
steam_root="/c/Steam/SteamApps/common/Kerbal Space Program"
configuration="Release"
no_build=0
branch=""
remote="origin"
cleanup_prs=0
dry_run=0
pack_release=0
# the branch pull requests are merged into, and branches that are never deleted
base_branch="Dev"
protected_branches=("Dev" "master" "main" "HEAD")

usage() {
    sed -n '2,37p' "$0" | sed 's/^# \{0,1\}//'
}

fail() {
    echo -e "\e[31mError: $*\e[0m" >&2
    exit 1
}

info() {
    echo -e "\e[36m$*\e[0m"
}

arguments=("$@")
while [[ $# -gt 0 ]]; do
    case "$1" in
        -c|--configuration) configuration="${2:?missing configuration}"; shift 2 ;;
        --no-build)         no_build=1; shift ;;
        --ksp-root)         ksp_root="${2:?missing KSP folder}"; shift 2 ;;
        --ref-root)         ref_root="${2:?missing KSP 1.12.5 folder}"; shift 2 ;;
        -b|--branch)        branch="${2:?missing branch}"; shift 2 ;;
        --remote)           remote="${2:?missing remote}"; shift 2 ;;
        --pack-release)     pack_release=1; shift ;;
        --cleanup-prs)      cleanup_prs=1; shift ;;
        --dry-run)          dry_run=1; shift ;;
        -h|--help)          usage; exit 0 ;;
        *)                  usage; fail "unknown option: $1" ;;
    esac
done

[[ "$configuration" == "Release" || "$configuration" == "Debug" ]] || fail "configuration must be Release or Debug"
if [[ $pack_release -eq 1 ]]; then
    [[ "$configuration" == "Release" ]] || fail "--pack-release needs a Release build"
    [[ $no_build -eq 0 ]] || fail "--pack-release always builds, it can't be used with --no-build"
fi

repo="${KK_BUILD_REPO:-$(cd "$(dirname "${BASH_SOURCE[0]}")" && pwd)}"

# With --branch git may replace or delete this file while it runs: go on in a copy of it
if [[ -n "$branch" && -z "${KK_BUILD_REPO:-}" ]]; then
    script_copy="$(mktemp)"
    cp "${BASH_SOURCE[0]}" "$script_copy"
    KK_BUILD_REPO="$repo" exec bash "$script_copy" "${arguments[@]}"
fi

# The copy is done: branches without a build.sh keep this one (as a file that isn't in git)
removed_untracked_script=0
finish_script_copy() {
    if [[ ! -f "$repo/build.sh" ]]; then
        cp "$0" "$repo/build.sh"
    elif [[ $removed_untracked_script -eq 1 ]] && ! cmp -s "$0" "$repo/build.sh"; then
        cp "$0" "$repo/build.sh.old"
        info "The branch has another build.sh, the one used until now is build.sh.old"
    fi
    rm -f "$0"
}
if [[ -n "${KK_BUILD_REPO:-}" ]]; then
    trap finish_script_copy EXIT
fi


is_protected() {
    local name="$1" current="$2" p
    [[ "$name" == "$current" ]] && return 0
    for p in "${protected_branches[@]}"; do
        [[ "$name" == "$p" ]] && return 0
    done
    return 1
}


# Deletes the local and remote branches of merged pull requests:
#  - branches whose commits are all in $remote/$base_branch (merged with a merge commit)
#  - with the GitHub CLI (gh, logged in): also branches of merged pull requests that were squashed or rebased,
#    but only while the branch still points at the commit that was merged (nothing added afterwards)
# Never: Dev, master, main, the current branch. Asks before deleting anything.
cleanup_merged_branches() {
    command -v git >/dev/null || fail "git not found"
    local base="$remote/$base_branch"
    local current
    current="$(git -C "$repo" rev-parse --abbrev-ref HEAD)"

    info "Fetching $remote (and pruning branches deleted there) ..."
    git -C "$repo" fetch --prune "$remote" || fail "git fetch $remote failed"
    git -C "$repo" rev-parse --verify --quiet "$base" >/dev/null || fail "$base not found"

    declare -A local_branches=() remote_branches=()
    local name

    # merged with a merge commit: everything is in the base branch
    while read -r name; do
        [[ -z "$name" ]] && continue
        is_protected "$name" "$current" || local_branches["$name"]="merged"
    done < <(git -C "$repo" for-each-ref --format='%(refname:short)' --merged "$base" refs/heads)

    while read -r name; do
        [[ -z "$name" ]] && continue
        is_protected "$name" "$current" || remote_branches["$name"]="merged"
    done < <(git -C "$repo" for-each-ref --format='%(refname:lstrip=3)' --merged "$base" "refs/remotes/$remote")

    # squashed / rebased pull requests: ask GitHub
    if command -v gh >/dev/null && gh auth status >/dev/null 2>&1; then
        info "Asking GitHub for merged pull requests ..."
        local oid tip
        while read -r name oid; do
            [[ -z "$name" ]] && continue
            is_protected "$name" "$current" && continue
            tip="$(git -C "$repo" rev-parse --verify --quiet "refs/heads/$name" || true)"
            if [[ -n "$tip" && "$tip" == "$oid" && -z "${local_branches[$name]:-}" ]]; then
                local_branches["$name"]="merged pull request"
            fi
            tip="$(git -C "$repo" rev-parse --verify --quiet "refs/remotes/$remote/$name" || true)"
            if [[ -n "$tip" && "$tip" == "$oid" && -z "${remote_branches[$name]:-}" ]]; then
                remote_branches["$name"]="merged pull request"
            fi
        done < <(cd "$repo" && gh pr list --state merged --limit 500 --json headRefName,headRefOid,isCrossRepository \
                    --jq '.[] | select(.isCrossRepository | not) | "\(.headRefName) \(.headRefOid)"')
    else
        echo "GitHub CLI (gh) not found or not logged in: only branches merged with a merge commit are found."
    fi

    if [[ ${#local_branches[@]} -eq 0 && ${#remote_branches[@]} -eq 0 ]]; then
        info "No branches of merged pull requests to delete."
        return
    fi

    echo
    if [[ ${#local_branches[@]} -gt 0 ]]; then
        echo "Local branches:"
        for name in $(printf '%s\n' "${!local_branches[@]}" | sort); do
            echo "  $name  (${local_branches[$name]})"
        done
    fi
    if [[ ${#remote_branches[@]} -gt 0 ]]; then
        echo "Branches on $remote:"
        for name in $(printf '%s\n' "${!remote_branches[@]}" | sort); do
            echo "  $name  (${remote_branches[$name]})"
        done
    fi
    echo

    if [[ $dry_run -eq 1 ]]; then
        info "Dry run: nothing deleted."
        return
    fi
    local answer
    read -r -p "Delete these branches? [y/N] " answer
    if [[ "$answer" != "y" && "$answer" != "Y" ]]; then
        info "Nothing deleted."
        return
    fi

    for name in $(printf '%s\n' "${!local_branches[@]}" | sort); do
        if [[ "${local_branches[$name]}" == "merged" ]]; then
            # -d: git refuses if the branch isn't fully merged after all
            git -C "$repo" branch -d "$name" || echo "Kept $name"
        else
            # squashed pull request: its commits aren't in the base branch, but the branch is exactly what was merged
            git -C "$repo" branch -D "$name" || echo "Kept $name"
        fi
    done
    if [[ ${#remote_branches[@]} -gt 0 ]]; then
        # shellcheck disable=SC2046
        git -C "$repo" push "$remote" --delete $(printf '%s\n' "${!remote_branches[@]}" | sort) \
            || echo "Some branches on $remote could not be deleted (permissions or already gone)."
    fi
    echo -e "\e[32mDone.\e[0m"
}


if [[ $cleanup_prs -eq 1 ]]; then
    cleanup_merged_branches
    exit 0
fi

ksp_root="$(cygpath -u "$ksp_root")"
[[ -f "$ksp_root/KSP_x64_Data/Managed/Assembly-CSharp.dll" ]] || fail "KSP not found in '$ksp_root'. Use --ksp-root or set KK_KSP_ROOT."
info "KSP folder: $ksp_root"


is_retooled() {
    grep -qi "retooled" "$1/buildID64.txt" 2>/dev/null
}

if [[ $no_build -eq 0 ]]; then
    if [[ -n "$ref_root" ]]; then
        ref_root="$(cygpath -u "$ref_root")"
    elif is_retooled "$ksp_root"; then
        ref_root="$steam_root"
    else
        ref_root="$ksp_root"
    fi
    [[ -f "$ref_root/KSP_x64_Data/Managed/Assembly-CSharp.dll" ]] \
        || fail "No KSP 1.12.5 to build against in '$ref_root'. Use --ref-root or set KK_REF_ROOT."
    ! is_retooled "$ref_root" \
        || fail "'$ref_root' is KSP Retooled, the DLL would not load in 1.12.5. Use --ref-root or set KK_REF_ROOT to a KSP 1.12.5."
    [[ -f "$ref_root/GameData/000_Harmony/0Harmony.dll" ]] \
        || fail "Harmony not found in '$ref_root/GameData/000_Harmony'. It is needed to build."
fi


find_msbuild() {
    # vswhere knows every Visual Studio / Build Tools installation
    local vswhere="/c/Program Files (x86)/Microsoft Visual Studio/Installer/vswhere.exe"
    if [[ -x "$vswhere" ]]; then
        local found
        found="$(MSYS_NO_PATHCONV=1 "$vswhere" -latest -prerelease -products '*' -requires Microsoft.Component.MSBuild -find 'MSBuild\**\Bin\MSBuild.exe' | sed -n 1p | tr -d '\r')"
        if [[ -n "$found" && -f "$(cygpath -u "$found")" ]]; then
            cygpath -u "$found"
            return
        fi
    fi
    # otherwise look in the usual folders (newest first)
    local candidates
    shopt -s nullglob
    candidates=("/c/Program Files/Microsoft Visual Studio"/*/*/MSBuild/Current/Bin/MSBuild.exe
                "/c/Program Files (x86)/Microsoft Visual Studio"/*/*/MSBuild/Current/Bin/MSBuild.exe)
    shopt -u nullglob
    if [[ ${#candidates[@]} -gt 0 ]]; then
        printf '%s\n' "${candidates[@]}" | sort -r | sed -n 1p
        return
    fi
    command -v msbuild.exe || command -v MSBuild.exe || true
}


switch_to_remote_branch() {
    local name="$1"
    command -v git >/dev/null || fail "git not found"
    # "origin/feature/x" -> "feature/x"
    name="${name#"$remote"/}"

    info "Fetching $remote/$name ..."
    git -C "$repo" fetch "$remote" "$name" || fail "git fetch $remote $name failed. Nothing was built or copied."

    # a build.sh that isn't in git would stop git when the branch has one
    if [[ -f "$repo/build.sh" ]] && [[ -z "$(git -C "$repo" ls-files -- build.sh)" ]] \
        && { git -C "$repo" cat-file -e "$remote/$name:build.sh" || git -C "$repo" cat-file -e "$name:build.sh"; } 2>/dev/null; then
        rm "$repo/build.sh"
        removed_untracked_script=1
    fi

    if git -C "$repo" show-ref --verify --quiet "refs/heads/$name"; then
        # the local branch exists: switch to it and fast-forward it to the remote branch
        git -C "$repo" switch "$name" || fail "git switch $name failed (uncommitted changes in the way?). Nothing was built or copied."
        info "Updating $name from $remote/$name ..."
        git -C "$repo" merge --ff-only "$remote/$name" \
            || fail "The local branch $name has commits that $remote/$name doesn't have (can't fast-forward). Merge or reset it by hand."
    else
        # a new local branch that tracks the remote one
        git -C "$repo" switch -c "$name" --track "$remote/$name" || fail "git switch -c $name failed. Nothing was built or copied."
    fi
    info "On $name at $(git -C "$repo" log -1 --format='%h %s')"
}


# The version in KerbalKonstructs.version: MAJOR.MINOR.PATCH.BUILD of its "VERSION" (not of "KSP_VERSION")
read_mod_version() {
    local file="$1" content block part version=""
    [[ -f "$file" ]] || fail "$file not found"
    content="$(tr -d '[:space:]' < "$file")"
    [[ "$content" =~ \"VERSION\":\{([^}]*)\} ]] || fail "No VERSION in $file"
    block="${BASH_REMATCH[1]}"
    for part in MAJOR MINOR PATCH BUILD; do
        [[ "$block" =~ \"$part\":([0-9]+) ]] || fail "No $part in the VERSION of $file"
        version+="${version:+.}${BASH_REMATCH[1]}"
    done
    echo "$version"
}


# Stops when one of the two assembly versions isn't the given one. The lines with @MAJOR@ (for GitHub's build) don't count.
check_assembly_versions() {
    local expected="$1" file="$2" name found wrong=0
    [[ -f "$file" ]] || fail "$file not found"
    for name in AssemblyFileVersion AssemblyInformationalVersion; do
        found="$(sed -nE "s/^[[:space:]]*\[assembly:[[:space:]]*$name\(\"([^\"@]*)\"\)\].*/\1/p" "$file")"
        if [[ "$found" != "$expected" ]]; then
            echo "  $name is ${found:-missing}, KerbalKonstructs.version has $expected" >&2
            wrong=1
        fi
    done
    [[ $wrong -eq 0 ]] || fail "The versions are different. Correct $file or KerbalKonstructs.version. Nothing was built or packed."
}


# Uncommitted changes go into the zip, new files don't: say so before building
warn_about_local_changes() {
    local changed untracked
    # the DLL of the CPLC stand-in is in git and changes with every build
    changed="$(git -C "$repo" status --porcelain --untracked-files=no -- src GameData ':!GameData/CustomPreLaunchChecks/CustomPreLaunchChecks.dll')"
    untracked="$(git -C "$repo" ls-files --others --exclude-standard -- GameData)"
    if [[ -n "$changed" ]]; then
        echo -e "\e[33mWarning: uncommitted changes, they will be in the release:\e[0m\n$changed"
    fi
    if [[ -n "$untracked" ]]; then
        echo -e "\e[33mWarning: files that aren't in git, they will NOT be in the release:\e[0m\n$untracked"
    fi
}


# Packs GameData into Kerbal-Konstructs-<version>.zip in the repository folder (an older one is replaced)
pack_release_zip() {
    local version="$1"
    local zip_name="Kerbal-Konstructs-$version.zip"
    # Windows' own tar (Windows 10 and later) writes zip files, the one of Git Bash doesn't
    local tar_exe list packed
    tar_exe="$(cygpath -u "${SYSTEMROOT:-C:\\Windows}")/System32/tar.exe"
    [[ -x "$tar_exe" ]] || fail "$tar_exe not found, can't write the zip"

    list="$(mktemp)"
    {
        git -C "$repo" -c core.quotePath=false ls-files -- GameData
        # built, not in git
        echo "GameData/KerbalKonstructs/KerbalKonstructs.dll"
    } | sort -u > "$list"

    info "Packing $(wc -l < "$list") files into $zip_name ..."
    rm -f "$repo/$zip_name"
    (cd "$repo" && "$tar_exe" --format zip -cf "$zip_name" -T "$(cygpath -w "$list")") \
        || { rm -f "$repo/$zip_name" "$list"; fail "Packing failed."; }

    # every file is in it
    packed="$(cd "$repo" && "$tar_exe" -tf "$zip_name" | tr -d '\r' | sort -u)"
    if [[ "$packed" != "$(cat "$list")" ]]; then
        rm -f "$repo/$zip_name" "$list"
        fail "The zip doesn't have the files it should have, it was deleted."
    fi
    rm -f "$list"
    echo -e "\e[32mDone: $repo/$zip_name ($(du -h "$repo/$zip_name" | cut -f1))\e[0m"
}


# KSP locks the DLL in its folder while it runs (a release isn't copied there)
if [[ $pack_release -eq 0 ]] && tasklist //FI "IMAGENAME eq KSP_x64.exe" 2>/dev/null | grep -i "KSP_x64.exe" >/dev/null; then
    fail "KSP is running. Quit KSP first, it locks KerbalKonstructs.dll."
fi

# switch to the branch first (git keeps uncommitted changes; it stops if they would be overwritten)
if [[ -n "$branch" ]]; then
    switch_to_remote_branch "$branch"
fi

target="Build"
if [[ $pack_release -eq 1 ]]; then
    command -v git >/dev/null || fail "git not found"
    version="$(read_mod_version "$repo/GameData/KerbalKonstructs/KerbalKonstructs.version")"
    check_assembly_versions "$version" "$repo/src/Properties/AssemblyInfo.cs"
    info "Release $version from $(git -C "$repo" rev-parse --abbrev-ref HEAD) at $(git -C "$repo" log -1 --format='%h %s')"
    warn_about_local_changes
    # everything new, nothing left from an earlier build
    target="Rebuild"
fi

if [[ $no_build -eq 0 ]]; then
    msbuild="$(find_msbuild)"
    [[ -n "$msbuild" ]] || fail "MSBuild not found. Install Visual Studio or the Visual Studio Build Tools (.NET desktop build tools)."
    info "MSBuild: $msbuild"
    info "Building $configuration against $ref_root ..."
    # "-" switches and no path conversion: Git Bash would otherwise turn "/p:..." into a path.
    # The whole solution: KerbalKonstructs.csproj and src/CPLCStub/CPLCStub.csproj (GameData/CustomPreLaunchChecks).
    # KK's post-build event (delete obj, create_zip.sh in Release) is switched off: create_zip.sh isn't in the repository.
    MSYS_NO_PATHCONV=1 "$msbuild" "$(cygpath -w "$repo/KerbalKonstructs.sln")" -nologo -verbosity:minimal "-t:$target" \
        "-p:Configuration=$configuration" "-p:KSPRoot=$(cygpath -w "$ref_root")" "-p:PostBuildEvent=" \
        || fail "Build failed. Nothing was copied or packed."
fi

if [[ $pack_release -eq 1 ]]; then
    pack_release_zip "$version"
    exit 0
fi

info "Copying $repo/GameData -> $ksp_root/GameData ..."
cp -rf --preserve=timestamps "$repo/GameData/." "$ksp_root/GameData/" || fail "Copying failed."
echo -e "\e[32mDone.\e[0m"
