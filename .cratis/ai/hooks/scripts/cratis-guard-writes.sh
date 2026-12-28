#!/usr/bin/env bash
# cratis-ai-managed: hooks/scripts/cratis-guard-writes.sh
# PreToolUse hook — hard block on writes that must never happen.
#
# Exits 2 (block the tool call, stderr goes back to the model) for:
#   1. Dependency manifests — Directory.Packages.props, global.json, lockfiles, NuGet config
#                             (allowed by default for a github.com/Cratis origin)
#   2. Environment files    — .env and friends (secrets)
#   3. Agent controls       — permissions, hooks and installed managed corpus/adapters
#
# While jq is missing the guard cannot read the tool call, so it refuses every call.
#
# The manifest policy belongs to the session, never to the write target. The session repository is
# CLAUDE_PROJECT_DIR (else the checkout holding this script); its .cratis/ai.json
# allowDependencyManifestWrites (true allows, false blocks) decides, else its github.com/Cratis origin.
# The target repository can only tighten that: an explicit false, a non-Cratis origin without a setting,
# or no Git repository blocks; a target's true or Cratis origin never unlocks a blocking session.
# A session that cannot be determined blocks. Only manifests are affected; .env stays blocked.
#
# Escape hatch for the "unless explicitly asked" case — the user asks, you set it for the call:
#   CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1
set -euo pipefail

# SCRIPTDIR, not a path relative to the caller: shellcheck resolves a plain relative `source=`
# against the current working directory, and these hooks are linted from wherever CI happens to run.
script_directory="${BASH_SOURCE[0]%/*}"
[ "$script_directory" != "${BASH_SOURCE[0]}" ] || script_directory=.
# shellcheck source=SCRIPTDIR/hook-lib.sh
. "$script_directory/hook-lib.sh"

[ "${CRATIS_HOOKS_ALLOW_PROTECTED_WRITES:-0}" = "1" ] && exit 0

# This guard runs before every write, so it avoids subprocesses where a builtin does the same job:
# the helpers below return through REPLY instead of printing into a command substitution.
# Read stdin with the read builtin: opening /dev/stdin fails with ENXIO when stdin is a socket (Linux, Node pipes).
input=""
IFS= read -r -d '' input || true
[ -n "$input" ] || exit 0
hook_require_jq cratis-guard-writes CRATIS_HOOKS_ALLOW_PROTECTED_WRITES

parser_failed() {
    printf '%s\n' 'BLOCKED by cratis-guard-writes: parser failed; cannot check this tool call.' >&2
    exit 2
}

# One jq call reads every field the guard uses. Fields are NUL-terminated (embedded NULs are dropped,
# as a command substitution would drop them); a missing, null or false path is empty.
# The process substitution's exit status does not reach the reading group, and Bash 3.2 (macOS /bin/bash)
# cannot wait on its PID, so a sentinel field is written only after jq succeeds.
reference_mode=0 destructive_mode=0 reference_root=""
[ "${1:-}" != --references ] || reference_mode=1
if [ "${1:-}" = --destructive-references ]; then reference_mode=1; destructive_mode=1; fi
cwd="" file="" notebook="" new_content="" new_string="" references="" parser_status=""
{
    IFS= read -r -d '' cwd
    IFS= read -r -d '' file
    IFS= read -r -d '' notebook
    IFS= read -r -d '' new_content
    IFS= read -r -d '' new_string
    IFS= read -r -d '' references
    IFS= read -r -d '' parser_status
} < <(jq -j -s '
    def field(path): ([try (path // empty) catch empty] | first // "")
        | if type == "string" then . else tojson end
        | gsub("\u0000"; "");
    # Slurping parses the whole input before any output, and exactly one document is accepted,
    # so no field from a later document can stand in for the sentinel.
    if length == 1 then .[0] else error("expected one JSON document") end
    # Copilot CLI also runs Claude hooks, and names the file in `path`.
    | [field(.cwd), field(.tool_input.file_path // .tool_input.path), field(.tool_input.notebook_path),
     field(.tool_input.content), field(.tool_input.new_string), (field(.tool_input.file_paths) | if . == "" then "[]" else . end)]
    | .[] | ., "\u0000"
' <<<"$input" 2>/dev/null && printf 'ok\0') || parser_failed
[ "$parser_status" = "ok" ] || parser_failed
# Command substitution stripped trailing newlines from each field; keep that behaviour.
for field_name in cwd file notebook new_content new_string; do
    while [[ "${!field_name}" == *$'\n' ]]; do printf -v "$field_name" '%s' "${!field_name%$'\n'}"; done
done

[ -n "$cwd" ] || cwd="$(hook_repo_root)"
[ -n "$file" ] || file="$notebook"
[ -n "$file" ] || [ "$reference_mode" = 1 ] || exit 0

# dir_of / base_of / relative_to mirror dirname, basename and hook_relpath for the absolute,
# normalized paths used here. abspath mirrors hook_abspath. All return through REPLY.
dir_of() {
    REPLY="${1%/*}"
    [ -n "$REPLY" ] || REPLY=/
}

base_of() {
    REPLY="${1##*/}"
    [ -n "$REPLY" ] || REPLY=/
}

abspath() {
    case "$1" in
        /*) REPLY="$1" ;;
        *) REPLY="${2%/}/$1" ;;
    esac
}

relative_to() {
    local root="${2%/}"
    case "$1" in
        "$root"/*) REPLY="${1#"$root"/}" ;;
        *) REPLY="$1" ;;
    esac
}

# Lexically normalize before any Git lookup or parent walk, including nonexistent segments.
# Component parsing preserves spaces and glob characters without depending on realpath.
normalize_target_path() {
    local remaining="$1" normalized="" component
    while [ -n "$remaining" ]; do
        component="${remaining%%/*}"
        if [ "$remaining" = "$component" ]; then
            remaining=""
        else
            remaining="${remaining#*/}"
        fi
        case "$component" in
            "" | .) ;;
            ..) normalized="${normalized%/*}" ;;
            *) normalized="$normalized/$component" ;;
        esac
    done
    REPLY="${normalized:-/}"
}

# Resolution changes directory in this shell (no per-path fork); a directory that cannot be restored is undeterminable.
working_directory_lost() {
    printf 'BLOCKED by cratis-guard-writes: the working directory could not be restored while resolving a path.\n' >&2
    exit 2
}

# Whether $1 cannot be resolved for a reason other than being absent: the nearest existing ancestor is a
# non-directory, a symlink that does not resolve (dangling or looping), or a directory that is not searchable.
# A genuinely missing path is not an error. Builtins only.
path_resolution_error() {
    local candidate="$1"
    while :; do
        if [ -d "$candidate" ]; then
            [ -x "$candidate" ] && return 1
            return 0
        fi
        if [ -e "$candidate" ] || [ -L "$candidate" ]; then return 0; fi
        candidate="${candidate%/*}"
        [ -n "$candidate" ] || candidate=/
    done
}

# The path the kernel opens: each directory before a parent reference is resolved physically
# (symlinks followed) before the reference applies. A missing prefix keeps the lexical result; a prefix
# that fails to resolve for another reason sets kernel_strict so the caller fails closed (it is also set by
# physical_target_path). Returns through REPLY.
kernel_strict=0
kernel_target_path() {
    local remaining="$1" resolved="" component start="$PWD"
    kernel_strict=0
    while [ -n "$remaining" ]; do
        component="${remaining%%/*}"
        if [ "$remaining" = "$component" ]; then
            remaining=""
        else
            remaining="${remaining#*/}"
        fi
        case "$component" in
            "" | .) ;;
            ..)
                if cd -P -- "${resolved:-/}" 2>/dev/null; then
                    resolved="$PWD"
                    cd "$start" 2>/dev/null || working_directory_lost
                elif path_resolution_error "${resolved:-/}"; then
                    kernel_strict=1
                fi
                resolved="${resolved%/*}"
                ;;
            *)
                resolved="$resolved/$component"
                ;;
        esac
    done
    REPLY="${resolved:-/}"
}

block() {
    # Pi can run the bundled script in a consumer checkout; this root is only for diagnostics,
    # so it is looked up only when a write is actually refused.
    local root rel
    root="$(git -C "$cwd" rev-parse --show-toplevel 2>/dev/null || printf '%s\n' "$cwd")"
    relative_to "$file" "$root"
    rel="$REPLY"
    printf 'BLOCKED by cratis-guard-writes: %s\n\n%s\n\n%s\n' "$rel" "$1" "$2" >&2
    exit 2
}

# Check both the addressed path and its physical destination: settings may be symlinks to
# templates, and an innocently named link may target a protected file. Preserve missing suffixes.
physical_target_path() {
    local target="$1" directory suffix="" link hops=0 start="$PWD"
    physical_file=""
    while [ -L "$target" ]; do
        hops=$((hops + 1))
        # A loop or an unreadable link is an error, not a missing destination.
        [ "$hops" -le 40 ] || { kernel_strict=1; return 1; }
        link="$(readlink "$target")" || { kernel_strict=1; return 1; }
        dir_of "$target"
        abspath "$link" "$REPLY"
        target="$REPLY"
    done
    dir_of "$target"
    directory="$REPLY"
    base_of "$target"
    suffix="/$REPLY"
    if [ ! -d "$directory" ] && path_resolution_error "$directory"; then kernel_strict=1; return 1; fi
    while [ ! -d "$directory" ]; do
        [ "$directory" != "/" ] || return 1
        base_of "$directory"
        suffix="/$REPLY$suffix"
        dir_of "$directory"
        directory="$REPLY"
    done
    cd -P "$directory" 2>/dev/null || { kernel_strict=1; return 1; }
    directory="$PWD"
    cd "$start" 2>/dev/null || working_directory_lost
    physical_file="${directory%/}$suffix"
}

# The origin URL, looked up once per repository per run.
origin_cache_root=""
origin_cache_value=""
repository_origin() {
    if [ "$origin_cache_root" != "$1" ]; then
        origin_cache_value="$(git -C "$1" remote get-url origin 2>/dev/null || true)"
        origin_cache_root="$1"
    fi
    REPLY="$origin_cache_value"
}

# Case-insensitive ASCII match of the origin URL, equivalent to grep -Eiq on a single line.
origin_matches() {
    # C locale, as the grep it replaced ran: a non-ASCII letter (the Kelvin sign) must not match [a-z].
    local LC_ALL=C pattern="$1" matched=1
    shopt -s nocasematch
    # shellcheck disable=SC2034
    [[ "$REPLY" =~ $pattern ]] && matched=0
    shopt -u nocasematch
    return "$matched"
}

# One policy vocabulary for normal Write/Edit and whole-command reference checks.
manifest_patterns=(package.json Directory.Packages.props global.json NuGet.config yarn.lock package-lock.json pnpm-lock.yaml packages.lock.json)
environment_patterns=('.env' '.env.*' '*.env')
# The hook file of every harness, and the project settings that can switch those hooks off or load other tools. Keep this
# on one line of plain quoted patterns: cratis-guard-shell-writes-repair.mjs reads it.
control_patterns=('.claude/settings.json' '.claude/settings.local.json' '.mcp.json' '.pi/settings.json' '.pi/extensions/*' '.codex/hooks.json' '.codex/config.toml' '.cursor/hooks.json' '.cursor/mcp.json' '.github/hooks/*' '.github/copilot/settings.json' '.github/copilot/settings.local.json' '.opencode/plugin/*' '.opencode/plugins/*' '.opencode/opencode.json' '.opencode/opencode.jsonc' 'opencode.json' 'opencode.jsonc' '.cratis/ai.manifest.json' '.cratis/ai.json')
# Codex and OpenCode also load these from any folder between the repository root and the working directory. They match
# literal paths only: as reference globs they would turn every ordinary folder glob (src/*) into a control reference.
nested_control_patterns=('*/.codex/hooks.json' '*/.codex/config.toml' '*/.opencode/plugin/*' '*/.opencode/plugins/*' '*/.opencode/opencode.json' '*/.opencode/opencode.jsonc' '*/opencode.json' '*/opencode.jsonc')

# Glob-language intersection, not expansion/eval. A star has an epsilon transition and
# a character loop. The product automaton accepts iff the two patterns share a spelling.
# In a reference, everything from the first '{' to the last '}' becomes one star: brace
# expansion, however nested, quoted or escaped, only rewrites text inside that span. A
# reference bracket is never parsed: it is either a literal '[' or one any-character step
# to any later ']' in the same segment. Bash's reading is always one of those alternatives,
# so the class contents can only widen the match. References that mix braces with brackets,
# whose brace span holds '/', with anything but plain path characters outside the brace
# span (quoting, substitution and expansion syntax), or with dense brackets are not modeled at all: they fail closed (exit 2) so the work stays
# bounded.
IFS= read -r -d '' glob_program <<'AWK' || true
function tokens(s, side,    i, c, j, k, t, copy, jumps, first, closing) {
    s = tolower(s)
    if (side == 1) {
        copy = s
        if (s ~ /[@?*+!]\(/) exit 2
        if (index(s, "{") && index(s, "[")) exit 2
        if (gsub(/\[/, "[", copy) > 64) exit 2
        first = index(s, "{")
        for (k = length(s); k > first; k--) if (substr(s, k, 1) == "}") { closing = k; break }
        if (first && closing && s != "{}") {
            if (index(substr(s, first, closing - first + 1), "/")) exit 2
            if (substr(s, first, closing - first + 1) ~ /[$`'"\\]/) exit 2
            if (substr(s, 1, first - 1) substr(s, closing + 1) ~ /[^a-z0-9._\/*?,+=:@%-]/) exit 2
            s = substr(s, 1, first - 1) "*" substr(s, closing + 1)
        }
    }
    for (i = 1; i <= length(s); i++) {
        c = substr(s, i, 1); t = c; j = i
        # Only a standalone empty brace argument is literal; path placeholders can expand.
        if (c == "{" && s != "{}") {
            j = index(substr(s, i), "}")
            if (j) { j = i + j - 1; t = "*" } else j = i
            if (side == 1 && index(substr(s, i, j - i + 1), "/")) exit 2
        }
        N[side]++; A[side, N[side]] = t
        for (k = i; k <= j; k++) TOKEN[side, k] = N[side]
        if (c == "[" && side == 1) START[N[side]] = i
        i = j
    }
    TOKEN[side, length(s) + 1] = N[side] + 1
    for (t = 1; t <= N[side]; t++) {
        if (side != 1 || !(t in START)) continue
        for (k = START[t] + 2; k <= length(s); k++) {
            c = substr(s, k, 1)
            if (c == "/") break
            if (c != "]") continue
            # A ']' inside a brace star re-enters that star, which covers the rest of it.
            j = TOKEN[1, k] == TOKEN[1, k + 1] ? TOKEN[1, k] : TOKEN[1, k + 1]
            if (++jumps > 4096) exit 2
            JUMP[t, ++JUMPS[t]] = j
        }
    }
}
function push(i, j,    key) { key = i SUBSEP j; if (!(key in seen)) { seen[key] = 1; L[++last] = i; R[last] = j } }
function accepts(t, c, side) {
    if (side == 1 && c == "/" && (t == "*" || t == "?")) return 0
    return t == "*" || t == "?" || t == c
}
function compatible(a, b) {
    if (a != "*" && a != "?") return accepts(b, a, 2)
    if (b != "*" && b != "?") return accepts(a, b, 1)
    return 1
}
# Whether the reference and one policy pattern share a spelling. Every pattern starts from an empty automaton.
function intersects(pattern,    i, j, k, a, b, next_state) {
    for (i = 1; i <= N[2]; i++) delete A[2, i]
    N[2] = 0; last = 0; split("", seen)
    tokens(pattern, 2); push(1, 1)
    while (next_state < last) {
        if (last > 65536) exit 2
        i = L[++next_state]; j = R[next_state]
        if (i > N[1] && j > N[2]) return 1
        a = A[1, i]; b = A[2, j]
        if (a == "*") push(i + 1, j)
        if (b == "*") push(i, j + 1)
        if (i <= N[1] && j <= N[2] && compatible(a, b)) push(i + (a != "*"), j + (b != "*"))
        if (i <= N[1] && j <= N[2] && compatible("?", b)) for (k = 1; k <= JUMPS[i]; k++) push(JUMP[i, k], j + (b != "*"))
    }
    return 0
}
BEGIN {
    # One process for the whole list, one pattern per input line: policy patterns never hold a line break.
    tokens(ENVIRON["REF_LEFT"], 1)
    while ((status = (getline pattern)) > 0) if (intersects(pattern)) exit 0
    # 3 is the only "no match": the shell itself reports 1 when it cannot supply the list.
    exit status < 0 ? 2 : 3
}
AWK

names_match() {
    local value="$1" pattern status list LC_ALL=C
    shift
    [ "$#" -gt 0 ] || return 1
    if [ "$reference_pattern" = 1 ]; then
        # Standard input, not the environment, whose size the system limits.
        printf -v list '%s\n' "$@"
        if REF_LEFT="$value" LC_ALL=C awk "$glob_program" <<<"${list%$'\n'}"; then return 0
        else status=$?; [ "$status" = 3 ] || parser_failed; fi
        return 1
    fi
    for pattern in "$@"; do
        shopt -s nocasematch
        # Intentional policy glob matching, not literal filename equality.
        # shellcheck disable=SC2053
        if [[ "$value" == $pattern ]]; then shopt -u nocasematch; return 0; fi
        shopt -u nocasematch
    done
    return 1
}

# Directory references include owned descendants, without classifying every ordinary
# directory as a possible environment file. Normal Write/Edit classification is unchanged.
control_match() {
    local value="$1" reference_pattern="$reference_pattern" pattern LC_ALL=C
    shift
    if names_match "$value" "$@"; then return 0; fi
    # Do not turn a standalone placeholder into a path by appending descendants.
    [ "$value" != '{}' ] || return 1
    [ "$reference_mode" = 1 ] || return 1
    [ "$destructive_mode" != 1 ] || [ "$value" != '.' ] || return 0
    if [ "$reference_pattern" = 0 ]; then
        shopt -s nocasematch
        for pattern in "$@"; do
            if [[ "$pattern" == "${value%/}/"* ]]; then shopt -u nocasematch; return 0; fi
        done
        shopt -u nocasematch
        return 1
    fi
    names_match "${value%/}/*" "$@"
}

# ── 4. Agent controls and installed managed trees ─────────────────────────────
# Authoring requires committed framework source, not a mutable remote URL or new files.
authored_cache_root=""
authored_cache_status=1
authored_corpus_repository() {
    if [ "$authored_cache_root" != "$1" ]; then
        authored_cache_root="$1"
        authored_cache_status=1
        if git -C "$1" cat-file -e HEAD:Cratis.AI.slnx 2>/dev/null &&
            git -C "$1" cat-file -e HEAD:.cratis/ai/hooks/scripts/cratis-guard-writes.sh 2>/dev/null &&
            git -C "$1" show HEAD:Source/Pi.Plugin/package.json 2>/dev/null |
                jq -e -s 'length == 1 and .[0].name == "@cratis/pi" and .[0].type == "module"' >/dev/null 2>&1; then
            authored_cache_status=0
        fi
    fi
    return "$authored_cache_status"
}

# protectedPaths of one repository's .cratis/ai.json: globs relative to that root, additive to the built-ins.
# A declared entry is only (a) a literal file path (tools/guard.sh), (b) a literal folder with a trailing '/' (hooks/),
# or (c) a literal folder followed by a whole final segment '*' (hooks/*). A '*' anywhere else (inside a name such as
# *.sh or Source/*.ts, in a leading or middle segment, '**') would need a "could this folder hold a match" rule that
# folder operands (rm -rf, mv, rsync --delete, tar -C, unzip -d ...) cannot be given, so it is refused. The same literal-prefix
# machinery as the built-in controls then protects folders for every command shape. Characters: only A-Z a-z 0-9 . _ - /
# and that '*'. Anything else is refused.
protected_cache_root=""
protected_paths=()
protected_invalid=0
protected_config_root=""
protected_bad_entry=""
# The jq definition of a valid declared glob: the three accepted shapes (see above). Leading './' is
# dropped first, so the shape is judged on what is matched.
# shellcheck disable=SC2016
protected_glob_jq='
    def norm: until(startswith("./") | not; .[2:]);
    def shape: norm | split("/") as $s | ($s | length) as $n | ($s[-1]) as $last
        | all($s[]; . != "." and . != "..") and all($s[:-1][]; length > 0 and (contains("*") | not))
        and (($last | contains("*") | not) or ($last == "*" and $n > 1));
    def valid: type == "string" and length > 0 and (startswith("/") | not)
        and (explode | all(.[]; (. >= 48 and . <= 57) or (. >= 65 and . <= 90) or (. >= 97 and . <= 122) or . == 46 or . == 95 or . == 45 or . == 47 or . == 42))
        and shape;
'
load_protected_paths() {
    local root="$1" item index glob config="$1/.cratis/ai.json" items=() last
    [ "$protected_cache_root" != "$root" ] || return 0
    protected_cache_root="$root"
    protected_paths=()
    protected_invalid=0
    protected_bad_entry=""
    [ -e "$config" ] || [ -L "$config" ] || return 0
    if [ -f "$config" ]; then
        while IFS= read -r -d '' item; do items[${#items[@]}]="$item"; done < <(
            jq -j -s "$protected_glob_jq"'
                if length == 1 then .[0] else error("expected one JSON document") end
                | (if type == "object" then .protectedPaths else error("expected an object") end)
                | if . == null then []
                  elif type == "array" and length <= 256 and all(.[]; valid) then .
                  else error("invalid protectedPaths") end
                | (.[], "ok") | ., "\u0000"' "$config" 2>/dev/null
        )
    fi
    last=$((${#items[@]} - 1))
    if [ "$last" -lt 0 ] || [ "${items[$last]}" != ok ]; then
        protected_invalid=1
        # Best effort: name the first offending entry, when the file is readable enough to find one.
        protected_bad_entry="$(jq -r -s "$protected_glob_jq"'
            first(.[0].protectedPaths[]? | select(valid | not) | tojson | gsub("[^ -~]"; "?")) // empty' "$config" 2>/dev/null | head -c 200)" || protected_bad_entry=""
        return 0
    fi
    for ((index = 0; index < last; index++)); do
        glob="${items[$index]}"
        while [[ "$glob" == ./* ]]; do glob="${glob#./}"; done
        case "$glob" in */) glob="$glob*" ;; esac
        protected_paths[${#protected_paths[@]}]="$glob"
    done
}

# Whether the repository at policy_root treats target (absolute) as a control, by its own policy only.
agent_control_in_root() {
    local target="$1" policy_root="$2" target_rel managed pattern
    if [[ "$destructive_mode" == 1 && ( "$target" == / || "$policy_root" == "$target" || "$policy_root" == "$target"/* ) ]]; then target_rel='.'
    else relative_to "$target" "$policy_root"; target_rel="$REPLY"; fi
    # Policy files remain controls even in the authored corpus repository.
    if control_match "$target_rel" '.cratis/ai.manifest.json' '.cratis/ai.json'; then return 0; fi
    load_protected_paths "$policy_root"
    if [ "$protected_invalid" = 1 ]; then protected_config_root="$policy_root"; return 0; fi
    if [ "${#protected_paths[@]}" -gt 0 ] && control_match "$target_rel" "${protected_paths[@]}"; then return 0; fi
    if [ ! -f "$policy_root/.cratis/ai.manifest.json" ] && authored_corpus_repository "$policy_root"; then
        return 1
    fi
    if [ -f "$policy_root/.cratis/ai.manifest.json" ] || [ -d "$policy_root/.cratis/ai" ]; then
        # Project-owned files live inside the managed tree but belong to the repository, not the corpus:
        # rules under rules/project*, skills in a skills/project-* folder and the project gate overrides.
        # `project-` is reserved for them (the corpus verification rejects a corpus skill with that prefix), so
        # an install or update never ships a path that collides with one. Everything else stays protected.
        if control_match "$target_rel" '.cratis/ai/*' && ! names_match "$target_rel" '.cratis/ai/rules/project.md' '.cratis/ai/rules/project/*' '.cratis/ai/skills/project-*' '.cratis/ai/quality-gates.project.json'; then return 0; fi
        if [ -f "$policy_root/.cratis/ai.manifest.json" ] && control_match "$target_rel" '.claude/*' '.pi/*'; then
            # Integration paths, not corpus Files, establish adapter ownership.
            managed="$(jq -r '
                (.Integrations // []) | if type != "array" then empty else
                    .[] | select(type == "object") | select(.Path | type == "string")
                    | if (.Path | explode | any(.[]; . == 0 or . == 9 or . == 10 or . == 13)) then error("invalid integration path") else
                        .Path, (if .IsDirectory == true then .Path + "/*" else empty end) end
                  end
            ' "$policy_root/.cratis/ai.manifest.json" 2>/dev/null)" || parser_failed
            while IFS= read -r pattern; do
                [ -n "$pattern" ] || continue
                if control_match "$target_rel" "$pattern"; then return 0; fi
            done <<<"$managed"
        fi
    fi
    if [ "$reference_pattern" = 0 ] && names_match "$target_rel" "${nested_control_patterns[@]}"; then return 0; fi
    control_match "$target_rel" "${control_patterns[@]}"
}

# The target is judged by the policy of every enclosing repository, innermost first: a nested .git (a directory in a
# checkout, a file in a linked worktree) never hides an ancestor's controls. Keep the addressed spelling here, even
# when an adapter directory is a symlink.
agent_control_target() {
    local target="$1" directory
    dir_of "$target"
    directory="$REPLY"
    if [ "$destructive_mode" = 1 ]; then
        [ ! -d "$target" ] || directory="$target"
        # A mutation of the repository or any containing directory reaches its controls too.
        if [[ -n "$reference_root" && ( "$target" == / || "$reference_root" == "$target" || "$reference_root" == "$target"/* ) ]]; then
            directory="$reference_root"
        fi
    fi
    while :; do
        while [ ! -e "$directory/.git" ]; do
            [ "$directory" != "/" ] || return 1
            dir_of "$directory"
            directory="$REPLY"
        done
        if agent_control_in_root "$target" "$directory"; then return 0; fi
        [ "$directory" != "/" ] || return 1
        dir_of "$directory"
        directory="$REPLY"
    done
}

# ── Dependency manifests, lockfiles, SDK and NuGet configuration ──────────────
# Policy of one repository root: a boolean allowDependencyManifestWrites wins, else a github.com/Cratis origin.
repository_manifest_policy() {
    local setting="" root="$1"
    if [ -f "$root/.cratis/ai.json" ]; then
        # Only actual booleans override the default; jq's `// empty` would discard false.
        setting="$(jq -r '.allowDependencyManifestWrites | select(type == "boolean") | tostring' "$root/.cratis/ai.json" 2>/dev/null)" || parser_failed
    fi
    case "$setting" in
        true) return 0 ;;
        false) return 1 ;;
    esac
    repository_origin "$root"
    # Anchor host, owner and the single repository segment; never infer ownership from profiles.
    origin_matches '^(https://github\.com/|git@github\.com:|ssh://git@github\.com(:[0-9]+)?/)cratis/[a-z0-9_.-]+/?$'
}

# The session's policy, computed once. The session is fixed by the harness (CLAUDE_PROJECT_DIR, else the checkout
# holding this script), never by the write target, the payload cwd or the shell's working directory.
# Anything that cannot be determined blocks.
session_manifest_policy=""
session_manifests_allowed() {
    if [ -z "$session_manifest_policy" ]; then
        local session_root
        session_manifest_policy=1
        # A session the harness named but that is not a directory is undeterminable, never the script's checkout.
        if [ -n "${CLAUDE_PROJECT_DIR:-}" ] && [ ! -d "$CLAUDE_PROJECT_DIR" ]; then return 1; fi
        if session_root="$(hook_repo_root 2>/dev/null)" && session_root="$(git -C "$session_root" rev-parse --show-toplevel 2>/dev/null)"; then
            if repository_manifest_policy "$session_root"; then session_manifest_policy=0; fi
        fi
    fi
    return "$session_manifest_policy"
}

# Whether the repository owning $1 (an absolute path) permits manifest writes; the session decides first.
manifest_writes_allowed() {
    local target="$1" directory policy_root start="$PWD"
    # A prefix that cannot be resolved is never trusted.
    [ "$kernel_strict" != 1 ] || return 1
    # The session decides first; the target is only consulted to tighten it.
    session_manifests_allowed || return 1
    # New files can have nonexistent parents; find their nearest existing directory first.
    dir_of "$target"
    directory="$REPLY"
    while [ ! -d "$directory" ]; do
        [ "$directory" != "/" ] || return 1
        dir_of "$directory"
        directory="$REPLY"
    done
    # Follow existing directory symlinks before asking Git which repository owns the target.
    cd -P "$directory" 2>/dev/null || return 1
    directory="$PWD"
    cd "$start" 2>/dev/null || working_directory_lost
    policy_root="$(git -C "$directory" rev-parse --show-toplevel 2>/dev/null)" || return 1
    repository_manifest_policy "$policy_root"
}

# Batch directory inventory once per destructive call; ordinary references never inspect descendants.
inventory_directories=()

# Judge $file (already absolute and normalized) and its physical destination.
classify_resolved() {
    local physical_base=""
    base_of "$file"; base="$REPLY"
    physical_target_path "$file" || physical_file=""
    if [ -n "$physical_file" ]; then base_of "$physical_file"; physical_base="$REPLY"; fi
    if agent_control_target "$file" || { [ -n "$physical_file" ] && agent_control_target "$physical_file"; }; then
        classification=controls; return 0
    fi
    if names_match "$base" "${manifest_patterns[@]}" || names_match "$physical_base" "${manifest_patterns[@]}"; then
        # The addressed and the fully resolved destination are both authorized; either may refuse.
        if manifest_writes_allowed "$file" && { [ -z "$physical_file" ] || manifest_writes_allowed "$physical_file"; }; then
            # Preserve reference-pattern policy when resolution leaves the basename unchanged.
            [ "$base" != "$physical_base" ] || return 1
        else
            classification=manifest; return 0
        fi
    fi
    if names_match "$base" "${environment_patterns[@]}" || names_match "$physical_base" "${environment_patterns[@]}"; then
        classification=environment; return 0
    fi
    if [ "$destructive_mode" = 1 ]; then
        if [ -d "$file" ]; then inventory_directories[${#inventory_directories[@]}]="$file"; fi
        if [ -n "$physical_file" ] && [ "$physical_file" != "$file" ] && [ -d "$physical_file" ]; then
            inventory_directories[${#inventory_directories[@]}]="$physical_file"
        fi
    fi
    return 1
}

# Return the category, leaving normal Write/Edit diagnostics unchanged below. A path with parent references is
# judged on its lexical form and on the form the kernel opens; either may refuse it.
classify_file() {
    # reference_pattern is read by names_match and control_match through dynamic scope.
    local raw reference_pattern="${2:-0}"
    abspath "$1" "$cwd"; raw="$REPLY"
    normalize_target_path "$raw"; file="$REPLY"
    kernel_strict=0
    if classify_resolved; then return 0; fi
    case "$raw" in */.. | */../*) ;; *) return 1 ;; esac
    kernel_target_path "$raw"
    [ "$REPLY" != "$file" ] || [ "$kernel_strict" = 1 ] || return 1
    file="$REPLY"
    classify_resolved
}

if [ "$reference_mode" = 1 ]; then
    reference_root="$cwd"
    while [ ! -e "$reference_root/.git" ]; do
        if [ "$reference_root" = / ]; then reference_root=''; break; fi
        dir_of "$reference_root"; reference_root="$REPLY"
    done
    candidates=() parser_status=""
    while IFS= read -r -d '' candidate; do candidates[${#candidates[@]}]="$candidate"; done < <(
        jq -j 'if type == "array" and length <= 256 and all(.[]; type == "string" and (explode | all(.[]; . != 0 and . != 9 and . != 10 and . != 13)))
            then .[], "ok" else error("invalid reference candidates") end | ., "\u0000"' <<<"$references" 2>/dev/null
    )
    [ "${#candidates[@]}" -gt 0 ] || parser_failed
    last=$((${#candidates[@]} - 1))
    [ "${candidates[$last]}" = ok ] || parser_failed
    [ "$last" -gt 0 ] || exit 0
    unset 'candidates[last]'
    new_content=""
    for candidate in "${candidates[@]}"; do
        # Reflog selectors name revisions, unless the prefix or the literal path (or its symlink target) is protected.
        if [[ "$candidate" =~ ^[A-Za-z0-9._/-]*@\{(-?[0-9]+|upstream|push|u)\}$ ]] \
            && ! classify_file "${candidate%@*}" && ! classify_file "$candidate"; then continue; fi
        reference_pattern=0
        case "$candidate" in *'*'* | *'?'* | *'['* | *'{'* | *'@('* | *'+('* | *'!('*) reference_pattern=1 ;; esac
        if classify_file "$candidate" "$reference_pattern"; then printf '%s\n' "$candidate"; continue; fi
        # Inspect actual glob matches too, including symlinks to protected targets.
        if [ "$reference_pattern" = 1 ]; then
            count=0
            while IFS= read -r expanded; do
                count=$((count + 1)); [ "$count" -le 64 ] || parser_failed
                if classify_file "$expanded"; then printf '%s\n' "$candidate"; break; fi
            done < <(abspath "$candidate" "$cwd"; compgen -G "$REPLY" || true)
        fi
    done
    if [ "${#inventory_directories[@]}" -gt 0 ]; then
        inventory_status=0
        if command -v node >/dev/null 2>&1; then
            node "$script_directory/cratis-guard-writes-descendants.mjs" "$((${#environment_patterns[@]} + ${#nested_control_patterns[@]}))" \
                "${environment_patterns[@]}" "${nested_control_patterns[@]}" "${inventory_directories[@]}" || inventory_status=$?
        else inventory_status=2; fi
        case "$inventory_status" in
            0) ;;
            1) printf '%s\n' "${inventory_directories[0]}" ;;
            *)
                printf '%s\n' 'BLOCKED by cratis-guard-writes: directory inventory could not be completed.' >&2
                exit 2
                ;;
        esac
    fi
    exit 0
fi

[ -n "$new_content" ] || new_content="$new_string"
if ! classify_file "$file"; then exit 0; fi
case "$classification" in
    controls)
        if [ -n "$protected_config_root" ]; then block \
            "The repository's .cratis/ai.json is malformed${protected_bad_entry:+ at protectedPaths entry $protected_bad_entry} (protectedPaths must be an array of relative globs of letters, digits, . _ - and /, as a file 'tools/guard.sh', a folder 'locked/', or a folder with a whole final segment 'hooks/*'; a * inside a name is not accepted), so every path in this repository is treated as protected until a person fixes it." \
            "Instead: report the problem; a person must repair .cratis/ai.json. An explicitly authorized protected write requires CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1 in the harness environment. Do not retry through a shell write."; fi
        block \
        "This target controls the agent's permissions or extensions, or belongs to an installed managed corpus/adapter tree. Agent Write/Edit calls may not alter their own controls or managed instructions." \
        "Instead: report the intended change. Use 'cratis ai update' for managed files, or let a person change settings. An explicitly authorized protected write requires CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1 in the harness environment. Do not retry through a shell write." ;;
    manifest) block \
        "'$base' is a dependency manifest / lockfile / SDK or NuGet configuration file. .cratis/ai/rules/general.md (Source-of-Truth Discipline): don't change these unless explicitly asked." \
        "To allow dependency updates for this repository, set allowDependencyManifestWrites to true in .cratis/ai.json. If the user explicitly asked for this change, re-run the tool call with CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1 exported. Otherwise take the dependency as given and solve the problem in source." ;;
    environment) block \
        "'$base' is an environment file and normally holds secrets. Hooks block writing it so credentials are never authored, rewritten, or echoed by an agent." \
        "Instead: tell the user exactly which variable to set and let them edit the file. If they explicitly asked you to write it, re-run with CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1 exported." ;;
esac
