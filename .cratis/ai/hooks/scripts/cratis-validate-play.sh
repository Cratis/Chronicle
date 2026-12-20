#!/usr/bin/env bash
# cratis-ai-managed: hooks/scripts/cratis-validate-play.sh
# Called from the repository root by the quality gate, which requires cratis on PATH.
# Bash 3.2: Git paths are NUL-delimited and passed to the CLI as quoted arguments.
set -uo pipefail

configured_model_root() {
    [ -f .cratis/ai.json ] || return 0
    local configured physical repository
    configured="$(jq -r '.mcpServers.screenplay.root | strings' .cratis/ai.json)" || return 2
    [ -n "$configured" ] && [ -d "./$configured" ] || return 0
    repository="$(pwd -P)" || return 2
    physical="$(cd -P "./$configured" && pwd -P)" || return 2
    case "$physical" in
        "$repository") printf '.' ;;
        "$repository"/*) printf './%s' "${physical#"$repository"/}" ;;
    esac
}

uses_target_admission() {
    [ -f .cratis/ai.json ] || { printf 'false'; return 0; }
    jq -r --arg profile cratis/modeling/screenplay-stage '
        any(.profiles | arrays | .[] | strings; . == $profile or startswith($profile + "/"))
    ' .cratis/ai.json
}

application_name() {
    local root="$1"
    if [ "$root" = . ]; then root="$(pwd -P)" || return 2; fi
    jq -nr --arg folder "${root##*/}" '
        [$folder | scan("[A-Za-z0-9]+") | (.[0:1] | ascii_upcase) + .[1:]] | join("") |
        if test("^[A-Z]") then . else "App" + . end
    '
}

is_excluded() {
    case "$1" in
        */.ai-work/*|*/.cratis/*|*/.pi/*|*/.claude/*|*/node_modules/*|*/bin/*|*/obj/*) return 0 ;;
        *) return 1 ;;
    esac
}

inspect_model_sources() {
    local path
    source_count=0
    sole_source=''
    unsafe_folder=0
    unknown_sources=0
    while IFS= read -r -d '' path; do
        # An empty record means find finished successfully; EOF alone does not.
        [ -n "$path" ] || return 0
        # Folder discovery could follow a link and compile files outside the scanned tree.
        if [ -L "$path" ] && [ -d "$path" ]; then
            unsafe_folder=1
            if ! is_excluded "$path/"; then unknown_sources=1; fi
            continue
        fi
        [[ "$path" == *.[pP][lL][aA][yY] ]] || continue
        if is_excluded "$path"; then
            unsafe_folder=1
            continue
        fi
        if [ -L "$path" ]; then unsafe_folder=1; fi
        source_count=$((source_count + 1))
        sole_source="$path"
    done < <(find "$1" \( -type l -o \( ! -type d -iname '*.play' \) \) -print0 && printf '\0')
    return 1
}

configured_root="$(configured_model_root)" || exit 2
target_admission="$(uses_target_admission)" || exit 2
# Several JSON documents print several lines; anything but one boolean is unverified.
case "$target_admission" in true|false) ;; *) exit 2 ;; esac
roots=()
single_changes=()
complete=0
while IFS= read -r -d '' entry; do
    if [ -z "$entry" ]; then
        complete=1
        break
    fi
    file="./${entry:3}"
    if is_excluded "$file"; then continue; fi
    parent="${file%/*}"
    if [ -n "$configured_root" ] && [[ "$file" == "$configured_root"/* ]]; then
        model_root="$configured_root"
    else
        model_root="$parent"
        while [ "$model_root" != . ] && [ ! -f "$model_root/application.play" ]; do
            model_root="${model_root%/*}"
        done
        [ -f "$model_root/application.play" ] || model_root="$parent"
    fi

    for ((i=0; i<${#roots[@]}; i++)); do
        [ "${roots[i]}" != "$model_root" ] || break
    done
    if [ "$i" -eq "${#roots[@]}" ]; then
        roots+=("$model_root")
        single_changes+=("$file")
    else
        single_changes[i]=''
    fi
done < <(git status --porcelain=v1 -z --no-renames --untracked-files=all -- '*.play' && printf '\0')
if [ "$complete" -ne 1 ] || [ "${#roots[@]}" -eq 0 ]; then
    printf 'cratis-validate-play: UNVERIFIED — could not identify affected Screenplay models.\n' >&2
    exit 2
fi

failed=0
unverified=0
for ((i=0; i<${#roots[@]}; i++)); do
    model_root="${roots[i]}"
    single_change="${single_changes[i]}"
    [ -d "$model_root" ] || continue
    workspace=0
    if [ "$target_admission" = true ] && [ -f "$model_root/.screenplay/identities.json" ]; then
        # The CLI opens persisted identities and reads the application name only for a folder target.
        workspace=1
    fi
    if [ "$workspace" -eq 0 ] && [ -f "$model_root/application.play" ]; then
        target="$model_root/application.play"
    else
        if ! inspect_model_sources "$model_root"; then
            printf 'cratis-validate-play: UNVERIFIED — %s: could not list model sources.\n' "$model_root" >&2
            unverified=1
            continue
        fi
        if [ "$source_count" -eq 0 ] && [ "$unknown_sources" -eq 0 ]; then
            continue
        elif [ "$workspace" -eq 0 ] && [ "$source_count" -eq 1 ] && [ "$unknown_sources" -eq 0 ] && [ "$sole_source" = "$single_change" ] && [ "${single_change%/*}" = "$model_root" ] && [ -f "$single_change" ]; then
            target="$single_change"
        elif [ "$unsafe_folder" -eq 0 ]; then
            target="$model_root"
            if [ "$workspace" -eq 0 ]; then
                printf 'cratis-validate-play: validating folder %s (no single entry point).\n' "$target"
            fi
        else
            if [ "$workspace" -eq 1 ]; then
                printf 'cratis-validate-play: UNVERIFIED — %s: cannot safely validate the persisted workspace as a folder.\n' "$model_root" >&2
            else
                printf 'cratis-validate-play: UNVERIFIED — %s: add an application.play entry point to validate it\n' "$model_root" >&2
            fi
            unverified=1
            continue
        fi
    fi
    if [ -L "$target" ]; then
        printf 'cratis-validate-play: UNVERIFIED — %s: the entry point is a symbolic link.\n' "$target" >&2
        unverified=1
        continue
    fi
    args=(screenplay validate --executable)
    if [ "$target_admission" = true ]; then
        args+=(--target cratis)
        if [ "$workspace" -eq 0 ]; then
            name="$(application_name "$model_root")" || exit 2
            args+=(--name "$name")
        fi
    fi
    rc=0
    cratis "${args[@]}" "$target" || rc=$?
    [ "$failed" -ne 0 ] || failed="$rc"
done
[ "$unverified" -eq 0 ] || exit 2
exit "$failed"
