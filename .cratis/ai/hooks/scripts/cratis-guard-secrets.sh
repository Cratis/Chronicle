#!/usr/bin/env bash
# cratis-ai-managed: hooks/scripts/cratis-guard-secrets.sh
# PreToolUse hook (Bash) — hard block on shell commands that print credentials into the transcript.
#
# The general rule (rules/general.md) says a credential must never enter an agent transcript. The command
# classes that print one are full Kubernetes specs and secrets, the process environment, container inspection, secret-manager
# reads and credential files. This guard is what enforces it: every simple command in the shell command is
# found (quotes, $( ), backticks, subshells, pipelines, here-documents, `bash -c`, `eval`, `kubectl exec ... --`
# and `docker exec`, and the wrappers sudo/env/timeout/xargs/rtk are looked through) and classified. A command
# that names a protected file is subject to the conservative literal-command rule below.
# Exit 2 blocks the tool call and sends stderr back to the model; every other command exits 0. While jq is
# missing the guard cannot read the tool call, so it refuses every call.
#
# The guard is conservative: a command naming a protected file runs only as a single literal read or template
# copy, and other such commands must be split into literal calls. Names produced by programs, inherited values,
# aliases, functions, script files and recursive searches without named files remain outside its text analysis.
# Allowlisted safe shapes (each commented where it is implemented, each with specs): source-file names classified by
# real secret patterns, a leading plain NAME=VALUE, quoted commit and pull request text, literal here-document
# text for plain consumers, and link-target checks. Inline interpreter programs and executable heredocs share
# boundary-aware protected file vocabulary. This text filter is not a sandbox: encoded paths, external scripts
# and arbitrarily assembled names need OS-level protection. See ../README.md#inline-interpreter-policy.
# Anything else naming a protected file is refused.
#
# Escape hatch for a human who authorized the read — set in the environment the agent harness was started
# from, never inside the command (an assignment in the command is ignored):
#   CRATIS_HOOKS_ALLOW_SECRET_READS=1
set -euo pipefail

# SCRIPTDIR, not a path relative to the caller: shellcheck resolves a plain relative `source=`
# against the current working directory, and these hooks are linted from wherever CI happens to run.
# shellcheck source=SCRIPTDIR/hook-lib.sh
. "$(dirname "${BASH_SOURCE[0]}")/hook-lib.sh"

[ "${CRATIS_HOOKS_ALLOW_SECRET_READS:-0}" = "1" ] && exit 0

input="$(hook_read_stdin)"
[ -n "$input" ] || exit 0
hook_require_jq cratis-guard-secrets CRATIS_HOOKS_ALLOW_SECRET_READS

parser_failed() {
    printf '%s\n' 'BLOCKED by cratis-guard-secrets: parser failed; cannot check this tool call.' >&2
    exit 2
}

command_text="$(jq -r '.tool_input.command // empty' <<<"$input")" || parser_failed
[ -n "$command_text" ] || exit 0

# Filesystem resolution only returns link targets. The awk classifier below judges both these targets
# and decoded command words, so file-name exceptions cannot diverge between the two paths.
IFS= read -r -d '' link_program <<'LINKS' || true
emit_target() {
    [ -d "$1" ] && return 0
    case "$1" in *'
'*) printf 'E\n' ;; *) printf 'P:%s\n' "$1" ;; esac
}
# Walk components in filesystem order. Relative link targets start at their physical
# containing directory, and .. steps back from the directory actually reached.
resolve_link_path() {
    local remaining="$1" required="$2" tail="$3" part candidate target addressed suffix
    case "$remaining" in /*) resolved='' ;; esac
    case "$remaining" in */) remaining+=. ;; esac
    while [ -n "$remaining" ]; do
        part="${remaining%%/*}"
        case "$remaining" in */*) remaining="${remaining#*/}" ;; *) remaining='' ;; esac
        [ -n "$part" ] || continue
        if [ ! -d "${resolved:-/}" ]; then [ "$required" = 0 ]; return; fi
        [ -x "${resolved:-/}" ] || return 1
        case "$part" in
            .) continue ;;
            ..) resolved="${resolved%/*}"; continue ;;
        esac
        candidate="$resolved/$part"
        # /proc/self read through readlink names the short-lived readlink process; use this walker's
        # own process, whose cwd and root match the command's.
        case "$candidate" in /proc/self|/proc/thread-self) resolved="/proc/$$"; continue ;; esac
        if [ -L "$candidate" ]; then
            hops=$((hops + 1))
            [ "$hops" -le 16 ] || return 1
            # The sentinel keeps command substitution from stripping newlines in a target.
            target="$(readlink -n -- "$candidate" 2>/dev/null && printf '.')" || return 1
            target="${target%.}"
            # A /proc fd link to a pipe, socket or anonymous inode names no file to read.
            case "$resolved" in /proc/*)
                case "$target" in pipe:\[[0-9]*\]|socket:\[[0-9]*\]|anon_inode:*) return 0 ;; esac ;;
            esac
            case "$target" in /*) addressed="$target" ;; *) addressed="$resolved/$target" ;; esac
            suffix="${remaining:+/$remaining}$tail"
            emit_target "$addressed$suffix"
            resolve_link_path "$target" 1 "$suffix" || return 1
            emit_target "${resolved:-/}$suffix"
        elif [ -e "$candidate" ]; then
            resolved="$candidate"
        else
            # A descriptor the walker lacks belongs to the command being checked, not to a file;
            # its redirection operands are checked as words.
            case "$resolved" in /proc/[0-9]*/fd) [ -z "$remaining" ] && return 0 ;; esac
            # Ordinary words can name a path that does not exist yet; a link's own target cannot.
            [ "$required" = 0 ] || return 1
            resolved="$candidate${remaining:+/$remaining}"
            return 0
        fi
    done
    return 0
}
linked_targets_word() {
    local word="$1" resolved="${physical_cwd%/}" hops=0
    [ -n "$word" ] || return 0
    case "$word" in
        --*) return 0 ;;
        -?*) word="${word#-?}"; [ -n "$word" ] || return 0 ;;
    esac
    case "$word" in /*) ;; *) [ "$cwd_available" = 1 ] || return 0 ;; esac
    if resolve_link_path "$word" 0 ''; then
        [ "$hops" -eq 0 ] || emit_target "${resolved:-/}"
    else
        printf 'E\n'
    fi
}
unset CDPATH
cwd_available=1
cd -P -- "$1" 2>/dev/null || cwd_available=0
physical_cwd="$(pwd -P && printf '.')" || { printf 'E\n'; exit 0; }
physical_cwd="${physical_cwd%$'\n.'}"
if [ "$cwd_available" = 0 ]; then
    # An ordinary missing cwd has no relative operands to probe. Broken links or
    # inaccessible components still fail closed, and absolute operands are still checked.
    resolved="${physical_cwd%/}" hops=0
    if ! resolve_link_path "$1" 0 '' || [ -e "${resolved:-/}" ]; then
        printf 'E\n'
        exit 0
    fi
fi
shift
[ "$#" -le 5000 ] || { printf 'E\n'; exit 0; }
for link_word in "$@"; do linked_targets_word "$link_word"; done
LINKS

# The simple-copy exception reads names only. Match a superset of ordinary shell globbing
# (include hidden names and fold ASCII case), without evaluating a word as shell code.
IFS= read -r -d '' copy_glob_program <<'COPY_GLOB' || true
const { accessSync, constants, opendirSync } = require('node:fs');

function matches(name, pattern) {
    let n = 0, p = 0, star = -1, retry = 0;
    while (n < name.length) {
        if (pattern[p] === '*') { star = p++; retry = n; }
        else if (pattern[p] === '?' || pattern[p] === name[n]) { p++; n++; }
        else if (star !== -1) { p = star + 1; n = ++retry; }
        else return false;
    }
    while (pattern[p] === '*') p++;
    return p === pattern.length;
}

try {
    const [cwd, ...patterns] = process.argv.slice(1);
    accessSync(cwd, constants.R_OK | constants.X_OK);
    const directory = opendirSync(cwd, { encoding: 'latin1' });
    const folded = patterns.map(pattern => pattern.toLowerCase());
    let entries = 0, count = 0;
    for (let entry; (entry = directory.readSync()) !== null;) {
        if (++entries > 5000 || /[^\x20-\x7e]/.test(entry.name)) process.exit(3);
        for (const pattern of folded) {
            if (!matches(entry.name.toLowerCase(), pattern)) continue;
            if (++count > 200 || !/^[a-zA-Z0-9._@+=,:%-]+$/.test(entry.name) || entry.name.startsWith('-')) process.exit(3);
        }
    }
    directory.closeSync();
    console.log(`OK:${count}`);
} catch {
    process.exitCode = 3;
}
COPY_GLOB

# Directory exemptions are based on names only: do not read files or descend into symlinks.
# Exit 1 for a non-directory; any incomplete or unsafe directory scan denies the exemption.
IFS= read -r -d '' token_directory_program <<'TOKEN_DIRECTORY' || true
const { lstatSync, opendirSync, realpathSync } = require('node:fs');
const { join } = require('node:path');
const [cwd, operand, tokenPattern, codePattern] = process.argv.slice(1);
const tokenName = new RegExp(tokenPattern);
const codeName = new RegExp(codePattern);
let remaining = 5000;

function clean(path, depth) {
    if (depth > 32 || !lstatSync(path).isDirectory()) return false;
    const directory = opendirSync(path);
    try {
        for (let entry; (entry = directory.readSync()) !== null;) {
            if (--remaining < 0 || entry.name.includes('\uFFFD')) return false;
            const name = entry.name.toLowerCase();
            if (tokenName.test(name) && (!codeName.test(name) || entry.isDirectory())) return false;
            if (entry.isDirectory() && !clean(join(path, entry.name), depth + 1)) return false;
        }
        return true;
    } finally {
        directory.closeSync();
    }
}

try {
    let path = operand.startsWith('/') ? '/' : realpathSync(cwd);
    for (const part of operand.split('/')) {
        if (!part) continue;
        path = join(path, part);
        const entry = lstatSync(path, { throwIfNoEntry: false });
        if (entry?.isSymbolicLink()) process.exit(3);
        if (!entry?.isDirectory()) process.exit(1);
    }
    if (!clean(path, 0)) process.exitCode = 3;
} catch {
    process.exitCode = 3;
}
TOKEN_DIRECTORY

# Names only. Send candidates to the parser's existing path classifier; do not run grep or rg.
IFS= read -r -d '' search_tree_program <<'SEARCH_TREE' || true
const { opendirSync, realpathSync, statSync } = require('node:fs');
const { basename, join } = require('node:path');
const [available, tool, hidden, follow, ...args] = process.argv.slice(1);
const separator = args.indexOf('--');
const filters = args.slice(0, separator);
const roots = args.slice(separator + 1);
const rootLimit = 64, depthLimit = 48;
let remaining = Number(available), incomplete = false;
const queue = [];
const rootPaths = new Set();
const skipsHidden = tool === 'rg' || tool === 'ag';

// Portable basename subset: a filter we cannot model must not prove exclusion.
function matches(name, glob) {
    let n = 0, p = 0, star = -1, retry = 0;
    while (n < name.length) {
        if (glob[p] === '*') { star = p++; retry = n; }
        else if (glob[p] === '?' || glob[p] === name[n]) { p++; n++; }
        else if (star !== -1) { p = star + 1; n = ++retry; }
        else return false;
    }
    while (glob[p] === '*') p++;
    return p === glob.length;
}

const rules = filters.map(filter => {
    const eq = filter.indexOf('=');
    const insensitive = filter.startsWith('iinclude=') || filter.startsWith('iexclude=');
    const kind = filter.slice(insensitive ? 1 : 0, eq);
    const glob = filter.slice(eq + 1);
    const supported = /^[a-zA-Z0-9._*?-]{1,128}$/.test(glob);
    return { kind, match: supported ? name => matches(insensitive ? name.toLowerCase() : name, insensitive ? glob.toLowerCase() : glob) : () => kind === 'include' };
});
const omitDirectory = name => rules.some(rule => rule.kind === 'directory' && rule.match(name));
const fileRules = rules.filter(rule => rule.kind !== 'directory');
const positive = fileRules.some(rule => rule.kind === 'include');
function selected(name, underHidden) {
    let include = skipsHidden ? !positive : fileRules[0]?.kind !== 'include';
    let explicit = false;
    for (const rule of fileRules) {
        if (!rule.match(name)) continue;
        include = rule.kind === 'include';
        explicit = include;
    }
    return include && (!skipsHidden || hidden === '1' || !underHidden || explicit);
}

// Cheap superset of the filename rules, not a verdict. Only awk classifies these candidates.
const possible = /\.env|\.pem|\.p12|\.pfx|\.(?:key|jks|keystore|kdbx)|\/id_|\.kube|kubeconfig|\/\.(?:netrc|npmrc|pgpass|pypirc|git-credentials|config|microsoft|nuget|m2|docker|ssh|aws)(?:\/|$)|credential|(?:^|[\/._-])tokens?(?:$|[._-])|secrets\.ya?ml|\/environ$|\/run\/secrets\//i;
function candidate(path) {
    if (possible.test(path)) console.log(path.replace(/[\x00-\x1f\x7f]/g, '|'));
}

// Seed all roots before descending. Missing operands and duplicate roots spend no root slots.
function seed(root, glob = false) {
    try {
        const physical = realpathSync.native(root);
        const info = statSync(physical);
        const address = join(root);
        if (info.isFile() && (glob || selected(basename(root), false))) { candidate(root); candidate(physical); }
        if (!info.isDirectory()) return true;
        const key = address === physical ? physical : `${address}\0${physical}`;
        if (rootPaths.has(key)) return true;
        if (rootPaths.size === rootLimit) { incomplete = true; return true; }
        rootPaths.add(key);
        // A traversal-only --exclude-dir never exempts an explicit root operand.
        queue.push({ path: physical, address: address === physical ? '' : address, depth: 0, underHidden: false, parent: undefined });
        return true;
    } catch (error) {
        if (glob && !['ENOENT', 'ENOTDIR'].includes(error.code)) incomplete = true;
        return false;
    }
}

const asciiClasses = {
    alnum: /[a-zA-Z0-9]/, alpha: /[a-zA-Z]/, blank: /[ \t]/, cntrl: /[\x00-\x1f\x7f]/,
    digit: /[0-9]/, graph: /[!-~]/, lower: /[a-z]/, print: /[ -~]/, punct: /[!-/:-@\[-`{-~]/,
    space: /[ \t\n\r\f\v]/, upper: /[A-Z]/, xdigit: /[a-fA-F0-9]/,
};
function bracketMatcher(body) {
    const negated = body[0] === '!' || body[0] === '^';
    let rest = negated ? body.slice(1) : body;
    const members = [];
    let localeSensitive = false;
    while (rest) {
        const posix = /^\[:([a-z]+):\]/.exec(rest);
        if (posix && Object.hasOwn(asciiClasses, posix[1])) {
            const pattern = asciiClasses[posix[1]];
            members.push(c => pattern.test(c));
            localeSensitive = true;
            rest = rest.slice(posix[0].length);
        } else if (rest.startsWith('[')) {
            if (/^\[[:.=]/.test(rest)) return undefined;
            members.push(c => c === '[');
            rest = rest.slice(1);
        } else {
            const [from, separator, to] = rest;
            if (separator === '-' && to !== undefined) {
                if (from > to || to === '[') return undefined;
                members.push(c => from <= c && c <= to);
                localeSensitive = true;
                rest = rest.slice(from.length + 1 + to.length);
            } else {
                members.push(c => c === from);
                rest = rest.slice(from.length);
            }
        }
    }
    if (!members.length) return undefined;
    return c => (localeSensitive && c.codePointAt(0) > 127) || members.some(member => member(c)) !== negated;
}
// Only the shell parser's unquoted glob markers are special; literal metacharacters stay literal.
function compileSegment(segment) {
    const atoms = [];
    for (let i = 0; i < segment.length;) {
        const c = String.fromCodePoint(segment.codePointAt(i));
        if (c === '\x04') atoms.push(null);
        else if (c === '\x05') atoms.push(true);
        else if (c === '\x06') {
            const end = segment.indexOf('\x07', i + 1);
            if (end < 0) return undefined;
            const match = bracketMatcher(segment.slice(i + 1, end));
            if (!match) return undefined;
            atoms.push(match);
            i = end + 1;
            continue;
        } else atoms.push(c);
        i += c.length;
    }
    if (atoms.length > 256) return undefined;
    return name => {
        if (name.startsWith('.') && atoms[0] !== '.') return false;
        const chars = Array.from(name);
        let n = 0, p = 0, star = -1, retry = 0;
        while (n < chars.length) {
            const atom = atoms[p];
            if (atom === null) { star = p++; retry = n; }
            else if (atom === true || atom === chars[n] || (typeof atom === 'function' && atom(chars[n]))) { p++; n++; }
            else if (star !== -1) { p = star + 1; n = ++retry; }
            else return false;
        }
        while (atoms[p] === null) p++;
        return p === atoms.length;
    };
}
function readGlobSegment(dir, match, accept) {
    let directory;
    try {
        directory = opendirSync(dir || '/');
        // Older Bash versions can include these entries when the leading dot is explicit.
        for (const name of ['.', '..']) if (match(name)) accept(name);
        for (let entry; !incomplete && (entry = directory.readSync()) !== null;) {
            if (remaining === 0) { incomplete = true; return; }
            remaining--;
            if (match(entry.name)) accept(entry.name);
        }
    } catch (error) {
        if (!['ENOENT', 'ENOTDIR'].includes(error.code)) incomplete = true;
    } finally { directory?.closeSync(); }
}
function seedGlob(pattern, literal, bareStart) {
    const bareParent = bareStart ? bareStart.replace(/\/+$/, '') : null;
    const segments = pattern.slice(1).split('/');
    const matchers = new Map();
    for (const [i, segment] of segments.entries()) {
        if (!/[\x04-\x07]/.test(segment)) continue;
        const match = compileSegment(segment);
        if (!match) { incomplete = true; return; }
        matchers.set(i, match);
    }
    const pending = [{ path: '', index: 0 }];
    let matched = false;
    for (let item; !incomplete && (item = pending.pop());) {
        let { path, index } = item;
        while (index < segments.length && !matchers.has(index)) path += '/' + segments[index++];
        if (index === segments.length) {
            // A literal suffix after the last wildcard need not exist in every matched directory.
            if (seed(path, true)) matched = true;
            continue;
        }
        readGlobSegment(path, matchers.get(index), name => {
            if (name.startsWith('-') && path.replace(/\/+$/, '') === bareParent) { incomplete = true; return; }
            pending.push({ path: `${path}/${name}`, index: index + 1 });
        });
    }
    // Bash's default unmatched glob remains a literal operand.
    if (!matched && !incomplete) seed(literal, true);
}
for (let i = 0; i < roots.length && !incomplete; i += 4) {
    if (roots[i] === 'glob') seedGlob(roots[i + 1], roots[i + 2], roots[i + 3]);
    else seed(roots[i + 1]);
}

function scanDirectory(current) {
    const { path, address, depth, underHidden } = current;
    let directory;
    try {
        directory = opendirSync(path);
        for (let entry; (entry = directory.readSync()) !== null;) {
            if (remaining === 0) return false;
            remaining--;
            const name = entry.name;
            const childHidden = skipsHidden && (underHidden || name.startsWith('.'));
            if (childHidden && hidden !== '1' && !positive) continue;
            let target = path === '/' ? '/' + name : path + '/' + name;
            const lexical = address ? join(address, name) : target;
            let info = entry;
            if (entry.isSymbolicLink()) {
                if (follow !== '1') continue;
                try { target = realpathSync.native(target); info = statSync(target); }
                catch { continue; }
                // Do not follow cycles; a directory may still be reachable under another root.
                let ancestor = current;
                while (ancestor && ancestor.path !== target) ancestor = ancestor.parent;
                if (ancestor) continue;
            }
            if (info.isDirectory()) {
                if ((skipsHidden && name === '.git') || (rules.length && omitDirectory(name))) continue;
                if (depth === depthLimit) incomplete = true;
                else queue.push({ path: target, address: lexical === target ? '' : lexical, depth: depth + 1, underHidden: childHidden, parent: follow === '1' ? current : undefined });
            } else if (info.isFile() && (!fileRules.length || selected(name, childHidden))) {
                candidate(target);
                if (lexical !== target) candidate(lexical);
            }
        }
        return true;
    } catch { incomplete = true; return true; }
    finally { directory?.closeSync(); }
}

for (let i = 0; i < queue.length; i++) {
    if (!scanDirectory(queue[i])) { incomplete = true; break; }
}
console.log(`${remaining}:${incomplete ? 'incomplete' : 'clean'}`);
SEARCH_TREE

# Without a supplied working directory there are no literal links to resolve. Keep the cheap textual
# pre-filter, but always parse bulk-reader families: even a root operand can cover mounted secrets.
command_cwd="$(jq -r '.cwd // empty' <<<"$input")" || parser_failed
if [ -z "$command_cwd" ]; then
    probe=${command_text//\\$'\n'/}
    probe=${probe//[\'\"\\]/}
    probe_lower="$(printf '%s' "$probe" | tr '[:upper:]' '[:lower:]')" || parser_failed
    case "$probe_lower" in
        *kubectl*|*printenv*|*env*|*docker*|*podman*|*nerdctl*|*"gh "*|*vault*|*pulumi*|*show-secret*|*aws*|*"az "*|*gcloud*|*kubeconfig*|*.kube*|\
        *sh*|*extglob*|*set*|*emulate*|*'-o'*|*'+o'*|*globignore*|*export*|*declare*|*id_rsa*|*id_ed25519*|*id_ecdsa*|*id_dsa*|*.pem*|*.key*|*.p12*|*.pfx*|*.jks*|*.kdbx*|*token*|*.netrc*|*.npmrc*|\
        *credential*|*.pgpass*|*pypirc*|*secrets*|*.config*|*hosts.yml*|*node_options*|*perl5opt*|*perl5lib*|*perllib*|*rubyopt*|*rubylib*|*pythonstartup*|*pythonpath*|*pythonuserbase*|*pythonhome*|\
        *oc*|*grep*|*rg*|*ag*|*find*|*tar*|*cp*|*rsync*|*zip*|*diff*|*cd*) ;;
        *) case "$command_text" in
            *'$'*|*'*'*|*'?'*|*'['*|*'{'*|*'('*|*'^'*|*'~'*|*'`'*) ;;
            *) exit 0 ;;
        esac ;;
    esac
fi

# Never infer a missing hook cwd for filesystem-dependent glob decisions.
glob_shell_safe=1
if [[ -n "${BASH_ENV+x}" || -n "${ENV+x}" || -n "${GLOBIGNORE+x}" ]] || shopt -q dotglob || shopt -q nocaseglob || shopt -q nullglob; then glob_shell_safe=0; fi
# Keep the heredoc outside the command substitution for Bash 3.2.
run_parser() {
    # The parser exceeds Linux's per-argument limit. Feed its source on a separate descriptor.
    GS_LINK_PROGRAM="$link_program" GS_COPY_GLOB_PROGRAM="$copy_glob_program" GS_TOKEN_DIRECTORY_PROGRAM="$token_directory_program" GS_SEARCH_TREE_PROGRAM="$search_tree_program" \
        GS_COMMAND="$command_text" GS_CWD="$command_cwd" GS_CWD_FALLBACK="${command_cwd:-$PWD}" GS_GLOB_SAFE="$glob_shell_safe" \
        GS_EXEMPTION_PATHS="${1:-}" \
        LC_ALL=C awk -f /dev/fd/3 </dev/null 3<<'AWK'
function report(what, alt) {
    if (what in seen) return
    seen[what] = 1
    reports = reports sprintf("%s\t%s\n", what, alt)
}
function enqueue(text,    k) {
    if (text == "" || queued >= 64) return
    queue[++queued] = text
    QUEUE_COUNT[queued] = ncd
    for (k = 1; k <= ncd; k++) QUEUE_DIR[queued, k] = cwd_at(k)
    for (k = 1; k <= nlink_possible; k++) QUEUE_LINK[queued, k] = wrapped_link_dir(LINK_POSSIBLE[k])
    QUEUE_LINKS[queued] = nlink_possible
}
function wrapped_link_dir(dir,    j) {
    for (j = 1; j <= nwrap; j++) dir = literal_directory(WRAP_DIR[j], dir)
    return dir
}
function base(word) { word = tolower(word); sub(/.*\//, "", word); return word }

# ── tokenizer: splits text into simple commands, queueing nested command text ──
# Appends text to the current word and records how the shell reads each character in the parallel mask wmask:
# l literal (single-quoted, escaped or ANSI-C decoded), d inside double quotes, u unquoted, c command output.
# An uppercase mask character marks the first character after a quote boundary, including an empty segment.
function addw(text, kind,    k) {
    word = word text
    for (k = 1; k <= length(text); k++) { wmask = wmask (quote_boundary ? toupper(kind) : kind); quote_boundary = 0 }
}
function flush_word() {
    if (inword) { W[++nw] = word; WP[nw] = wplain; WM[nw] = wmask; WU[nw] = wunquoted; WT[nw] = wtranslated }
    word = ""; wmask = ""; inword = 0; wquoted = 0; wplain = 0; quote_boundary = 0; wunquoted = 0; wtranslated = 0
}
# Decodes the body of an ANSI-C string $'...' (i is just after the opening quote) into the word and returns the
# position after the closing quote. The same decoder is in cratis-guard-store-mutations.sh (`ansi_c`).
function ansi_c(s, i, n,    c, c2, v, d, k, lim, stop, digits) {
    stop = 0
    while (i <= n) {
        c = substr(s, i, 1)
        if (c == "\047") return i + 1
        if (c != "\\") { if (!stop) addw(c, "l"); i++; continue }
        c2 = substr(s, i + 1, 1); i += 2; v = -1
        if (c2 in ESC) v = ESC[c2]
        else if (c2 ~ /^[0-7]$/) {
            v = c2 + 0
            for (k = 0; k < 2 && substr(s, i, 1) ~ /^[0-7]$/; k++) { v = v * 8 + substr(s, i, 1); i++ }
            v = v % 256
        } else if (c2 == "x" || c2 == "u" || c2 == "U") {
            lim = (c2 == "x") ? 2 : (c2 == "u") ? 4 : 8; v = 0; digits = 0
            while (digits < lim && (d = tolower(substr(s, i, 1))) != "" && (d in HEX)) { v = v * 16 + HEX[d]; i++; digits++ }
            if (digits == 0) { if (!stop) addw("\\" c2, "l"); continue }
            if (c2 != "x" && v >= 128) { if (!stop) addw("?", "c"); continue }
        } else if (c2 == "c" && i <= n) { v = ORD[substr(s, i, 1)] % 32; i++ }
        else { if (!stop) addw("\\" c2, "l"); continue }
        if (v == 0) stop = 1
        else if (!stop) addw(CH[v], "l")
    }
    # An unterminated string leaves word boundaries uncertain: no test-filter exemption applies.
    filter_compound = 1
    return i
}
# Output redirections are removed before a command is analyzed, so a redirect never shifts a CLI's subcommand
# or operands (`kubectl get > /dev/stdout secrets`). Nothing is exempted: the command itself is still analyzed.
# A word is a redirection only when its whole operator lies in the word's unquoted prefix (WP: characters before
# the first quoted or escaped one), so `1">"b` and `">x"` stay operands; input redirections (`< file`) stay too.
function stem_boundary(t, start, finish, stem, nonliteral,    a, b, before, after, left, right, component, literal) {
    # Raw text of an expanding word is judged after expansion: braces and parameters are resolved
    # alternatives scanned separately; only unresolved globs and expansion markers stay non-literal.
    if (nonliteral == "expanding") literal = t !~ /[][?*()`~^\001-\007]/
    else literal = !nonliteral && t !~ /[][?*{}()$`~^\001-\007]/
    if (stem ~ /^\.(config|nuget|m2)\//) {
        # A shell wildcard cannot supply any of the directory separators in a store path.
        component = substr(t, start, finish - start + 1)
        left = stem
        if (gsub(/\//, "", component) != gsub(/\//, "", left) || substr(t, finish + 1, 1) ~ /[a-z0-9._\/-]/) return 0
    }
    if (stem == "/environ" && substr(t, finish + 1, 1) ~ /[a-z0-9_]/) return 0
    # `.env` followed by a letter or digit is part of a longer word (Org.EnvironmentalReporting); `.envrc` stays protected.
    # Allowlist: the boundary is released only when the stem is the literal text and the rest of its path component
    # is plain literal characters. Any expansion, quote, escape, glob or brace there may still resolve to `.envrc`.
    if (stem == ".env" && substr(t, finish + 1, 1) ~ /[a-z0-9]/ && substr(t, finish + 1) !~ /^rc([^a-z0-9]|$)/ &&
        substr(t, start, finish - start + 1) == ".env") {
        component = substr(t, finish + 1)
        sub(/[\/ \t\n].*$/, "", component)
        if (component ~ /^[a-z0-9._-]*$/) return 0
    }
    if (stem ~ /^\.(key|jks|keystore|kdbx)$/) {
        if (substr(t, finish + 1, 1) ~ /[a-z0-9_-]/) return 0
        # Ambiguous key words are credential extensions only at the end of a literal filename.
        if (literal && t !~ /\.(key|jks|keystore|kdbx)[.]*$/) return 0
    }
    if (stem !~ /^(id_rsa|id_ed25519|id_ecdsa|id_dsa|kubeconfig|credentials?)$/) return 1
    a = start; b = finish
    while (a > 1 && substr(t, a - 1, 1) ~ /[a-z0-9_]/) a--
    while (b < length(t) && substr(t, b + 1, 1) ~ /[a-z0-9_]/) b++
    if (stem ~ /^credentials?$/) {
        left = a; right = b
        while (left > 1 && substr(t, left - 1, 1) != "/") left--
        while (right < length(t) && substr(t, right + 1, 1) != "/") right++
        component = substr(t, left, right - left + 1)
        if (literal && component !~ /^credentials([.]|$)/ && substr(t, right + 1, 1) == "/") return 0
        # Never infer a source file from a partial component or an expansion. JSON is not source.
        if (literal && !nonliteral && (code_file(component) || build_file(component)) &&
            component !~ /credential.*\.(json|yaml|yml|xml|ini|toml|txt|conf|properties|config)([.]|$)/) return 0
        # The singular word is ordinary vocabulary; it marks a protected file only in credential JSON names.
        if (stem == "credential" && literal && component !~ /credential[^\/]*\.json([.]|$)/) return 0
    }
    before = substr(t, a - 1, 1); after = substr(t, b + 1)
    return !(before == "$" || before == "-" || (before == "{" && substr(t, a - 2, 1) == "$") || after ~ /^(=|\+=)/)
}
# The cache belongs to one input string. Zero marks an opener without a close before a word boundary.
function glob_end(t, p, ends,    j, n, depth, c, opens) {
    if (p in ends) return ends[p]
    n = length(t)
    for (j = p; j <= n; j++) {
        c = substr(t, j, 1)
        if (c ~ /[ \t\n\047"]/) break
        if (c == "(") {
            if (j in ends) {
                if (!ends[j]) break
                j = ends[j]
            } else { ends[j] = 0; opens[++depth] = j }
        } else if (c == ")") {
            ends[opens[depth--]] = j
            if (depth == 0) return j
        }
    }
    return 0
}
# Match the delimiter for a qualifier argument without interpreting its text.
function zsh_qualifier_arg_end(w, i, end, closes,    c, close_char, j) {
    c = substr(w, i, 1)
    if (c == "(" && (i in closes)) return closes[i] < end ? closes[i] : 0
    close_char = c == "[" ? "]" : (c == "{" ? "}" : (c == "<" ? ">" : (c == "(" ? ")" : c)))
    j = index(substr(w, i + 1, end - i - 1), close_char)
    return j ? i + j : 0
}
function zsh_qualifiers_run_code(w, m, start, end, explicit, closes,    i, c, arg, j, hit) {
    if (!explicit) {
        for (i = start; i < end; i++)
            if (substr(w, i, 1) == "|" && tolower(substr(m, i, 1)) == "u") return 0
    }
    for (i = start; i < end; i++) {
        c = substr(w, i, 1)
        if (c == ":") break # History modifiers consume the rest of the list.
        if (c == "(" && !explicit && tolower(substr(m, i, 1)) == "u") return 0
        arg = substr(w, i + 1, 1)
        # Keep signed numeric comparisons and delimited non-code arguments distinct from flags.
        if ((c ~ /^[acm]$/ && match(substr(w, i + 1, end - i - 1), /^[Mwdhms]?[+-]?[0-9]+/)) ||
            (c ~ /^[Ll]$/ && match(substr(w, i + 1, end - i - 1), /^[kKmMgGtTpP]?[+-]?[0-9]+/)) ||
            (c == "f" && match(substr(w, i + 1, end - i - 1), /^[=+-]?[0-7?]+/))) {
            i += RLENGTH; continue
        }
        if (c == "+" && arg ~ /^[A-Za-z0-9_]$/) hit = 1
        if (i + 1 < end && (c ~ /^[ePf]$/ || c ~ /^[ug]$/ && arg !~ /^[0-9]$/) &&
            (j = zsh_qualifier_arg_end(w, i + 1, end, closes))) {
            if (c == "e") hit = 1
            i = j
        }
    }
    return hit
}
function word_has_zsh_code_qualifier(w, m,    i, start, explicit, trailing, depth, opens, closes, c, suffix_mask) {
    if (!index(w, "(") || w !~ /[e+]/) return 0
    for (i = 1; i <= length(w); i++) {
        if (tolower(substr(m, i, 1)) != "u") continue
        c = substr(w, i, 1)
        # The tokenizer preserves backslashes inside a raw glob group.
        if (c == "\\") i++
        else if (c == "(") opens[++depth] = i
        else if (c == ")" && depth) {
            start = opens[depth--]; closes[start] = i
            explicit = substr(w, start + 1, 2) == "#q" && tolower(substr(m, start + 1, 2)) == "uu"
            # Brace alternatives and suffixes made of quotes or substitutions can leave the group at word end.
            suffix_mask = substr(m, i + 1, 1)
            trailing = i == length(w) || (tolower(suffix_mask) == "u" && substr(w, i + 1, 1) ~ /[,}]/) ||
                (!depth && (suffix_mask ~ /^[LCDUc]$/ || (suffix_mask == "u" && substr(w, i + 1, 1) == "$")))
            if ((explicit || trailing) && zsh_qualifiers_run_code(w, m, start + (explicit ? 3 : 1), i, explicit, closes)) return 1
        }
    }
    return 0
}
# Quoting and substitutions can supply qualifier flags after parsing. Look ahead from an
# active opening parenthesis without evaluating its contents or consuming shell syntax.
# Cache every group visited, including unclosed ones, so nested openers are not rescanned.
function scan_zsh_qualifier_groups(s, p, n, groups,    i, c, next_char, top, depth, closing, opener, substitution, expansions, syntax_at, pipe_at, start) {
    for (i = p; i <= n; i++) {
        c = substr(s, i, 1); top = closing[depth]
        if (c == "\\" && (top != "\047" || substr(s, opener[depth] - 1, 1) == "$")) {
            syntax_at = i++; continue
        }
        if (c == top) {
            start = opener[depth]
            expansions -= substitution[depth--]
            if (!expansions && c == ")" && (start in groups) && syntax_at > start) {
                next_char = substr(s, i + 1, 1)
                # A quoted or expanded suffix may disappear before globbing.
                groups[start] = substr(s, start + 1, 2) == "#q" ||
                    (pipe_at < start && next_char !~ /[^ ,}\t\r\n;&|)<>\047"$`]/ && (next_char != ")" || depth == 0))
            }
            if (depth == 0) return
            continue
        }
        if (top == "\047" || top == "`") continue
        if (c == "$") {
            syntax_at = i
            next_char = substr(s, i + 1, 1)
            if (next_char == "(" || next_char == "{") {
                closing[++depth] = next_char == "(" ? ")" : "}"
                opener[depth] = ++i; substitution[depth] = 1; expansions++
            }
            continue
        }
        if (c == "`" || (top != "\"" && (c == "\047" || c == "\""))) {
            syntax_at = i; closing[++depth] = c; opener[depth] = i; substitution[depth] = 0; continue
        }
        if (top == "\"") continue
        if (!expansions && c ~ /[ \t\r\n]/) return
        if (c == "(" || (top == "}" && c == "{")) {
            if (!expansions) groups[i] = 0
            closing[++depth] = c == "(" ? ")" : "}"; opener[depth] = i; substitution[depth] = 0
        } else if (!expansions && c == "|") pipe_at = i
    }
}
# A tilde outside the flags makes the result a pattern; inside it makes inserted strings patterns.
# The e flag expands the value again.
function zsh_parameter_changes_expansion(w, m,    i, j, kind, c, end, ends, span, flags) {
    if (!index(w, "$")) return 0
    for (i = 1; i <= length(w); i++) {
        kind = tolower(substr(m, i, 1))
        if (kind != "u" && kind != "d") continue
        if (kind == "u" && substr(w, i, 1) == "\\") { i++; continue }
        if (substr(w, i, 1) != "$") continue
        j = i + 1
        if (substr(w, j, 1) == "{" && substr(m, j, 1) == kind) {
            j++
            if (substr(w, j, 1) == "(" && substr(m, j, 1) == kind) {
                end = glob_end(w, j, ends)
                if (!end) continue
                span = substr(m, j, end - j + 1)
                if ((kind == "u" && span !~ /^u+$/) || (kind == "d" && span !~ /^d+$/)) continue
                flags = substr(w, j + 1, end - j - 1)
                if ((kind == "u" && index(flags, "~")) || flags ~ /^[A-Za-z0-9@%#^_+~!-]*e[A-Za-z0-9@%#^_+~!-]*$/) return 1
                j = end + 1
            }
        }
        if (kind != "u") continue
        for (; substr(m, j, 1) == "u"; j++) {
            c = substr(w, j, 1)
            if (c == "~") return 1
            if (c != "^" && c != "=") break
        }
    }
    return 0
}
function report_zsh_code_qualifier() {
    report("zsh glob qualifiers that run code are not supported", "quote the pattern or list files first")
}
# Memoized matching keeps stars and grouped globs bounded by the length of a protected stem.
# Two literal characters are required: a generic pattern such as *.md is not a protected name.
function glob_negation(t, p) { return substr(t, p, 1) ~ /^[~^]$/ && p > 1 && substr(t, p - 1, 1) !~ /[\/=:]/ }
function stem_match(t, stem, p, k, literals, wildcard, ends,    key, c, end, nextp, j, result, bracket) {
    key = p SUBSEP k SUBSEP literals SUBSEP wildcard
    if (key in SM) return SM[key]
    if (k > length(stem)) return SM[key] = (wildcard && literals >= 2 ? p - 1 : 0)
    c = substr(t, p, 1)
    if (c == "" || c ~ /[\001-\007]/) return SM[key] = 0
    nextp = 0
    if (c ~ /[?*+@!]/ && substr(t, p + 1, 1) == "(") nextp = glob_end(t, p + 1, ends) + 1
    else if (c == "(" && (end = glob_end(t, p, ends))) nextp = end + 1
    if (nextp > p || c == "*" || glob_negation(t, p)) {
        if (!nextp) nextp = p + 1
        for (j = k; j <= length(stem) + 1; j++) {
            result = stem_match(t, stem, nextp, j, literals, 1, ends)
            if (result) return SM[key] = result
        }
    } else if (c == "?") return SM[key] = stem_match(t, stem, p + 1, k + 1, literals, 1, ends)
    else if (c == "[" && (end = bracket_end(t, p)) > 0) {
        bracket = substr(t, p + 1, end - p - 1)
        if (bracket !~ /[ \t\n\047"]/ && substr(stem, k, 1) ~ rxize("\006" bracket "\007"))
            return SM[key] = stem_match(t, stem, end + 1, k + 1, literals, 1, ends)
    } else if (c == substr(stem, k, 1)) return SM[key] = stem_match(t, stem, p + 1, k + 1, literals < 2 ? literals + 1 : 2, wildcard, ends)
    return SM[key] = 0
}
function stem_units(t, start, stem, ends) {
    delete SM
    return stem_match(t, stem, start, 1, 0, 0, ends)
}
function test_filter_option(w) {
    return w ~ /^(-method|-class|-namespace|-trait|-filterVSTest|--filter|--filter-method|--filter-class|--filter-namespace|--treenode-filter)$/
}
# Only inert type/namespace data can release credential vocabulary; literal secret filenames stay protected.
function inert_test_filter(w, m) {
    return w != "" && length(w) == length(m) && w !~ /^[-.~@]/ &&
        w !~ /[\/\\$`<>;|&[:cntrl:]]/ && !expands(w, m) && sensitive_path(w) == ""
}
# dotnet's own arguments can change what runs (-p:RunCommand=..., --launch-profile, adapter paths), so before `--`
# only the project, build switches and filters are accepted; everything after `--` goes to the test application.
# The command must be fully literal: an expansion or response file could supply any of those arguments.
function plain_dotnet_args(A, M, n,    k, w) {
    for (k = 1; k <= n; k++) if (expands(A[k], M[k]) || length(A[k]) != length(M[k])) return 0
    for (k = 3; k <= n && A[k] != "--"; k++) {
        w = A[k]
        if (test_filter_option(w) || w ~ /^(--project|-c|--configuration|-f|--framework|-v|--verbosity)$/) {
            if (++k <= n && A[k] ~ /^[-@]/) return 0
            continue
        }
        if (w ~ /^--(no-build|no-restore|nologo|no-launch-profile)$/) continue
        if (w ~ /^--(project|configuration|framework|verbosity)=[^-@]/) continue
        if (w ~ /^--[^=]+=/ && test_filter_option(substr(w, 1, index(w, "=") - 1))) continue
        if (k == 3 && w !~ /^[-\/@+]/ && w !~ /[=:]/) continue
        return 0
    }
    return 1
}
function credential_filter_slots(A, M, n,    k, w, eq) {
    delete CF
    # Compound commands keep the existing fail-closed credential verdict across command separators.
    if (filter_compound) return
    # Only the .NET test runner takes filter data; a reader's operand that looks like an option stays a path.
    if (tolower(base(A[1])) != "dotnet" || A[2] !~ /^(test|run)$/ || !plain_dotnet_args(A, M, n)) return
    # Start after the subcommand, and consume exactly one value even when it is another option or is unsafe.
    for (k = 3; k <= n; k++) {
        w = A[k]
        if (test_filter_option(w)) {
            k++
            if (k <= n && inert_test_filter(A[k], M[k])) CF[k] = 1
        } else if (w ~ /^--[^=]+=/ && test_filter_option(substr(w, 1, index(w, "=") - 1))) {
            eq = index(w, "=")
            if (inert_test_filter(substr(w, eq + 1), substr(M[k], eq + 1))) CF[k] = 1
        }
    }
}
function stem_scan(text, mode, nonliteral, test_filter, credential_filter,    t, k, stem, pos, offset, first, found, end, p, candidate, ends) {
    t = tolower(text)
    for (k = 1; k <= nstem; k++) {
        if (credential_filter && STEM[k] ~ /^credentials?$/) continue
        stem = STEM[k]; offset = 0
        while ((pos = index(substr(t, offset + 1), stem)) > 0) {
            pos += offset; end = pos + length(stem) - 1
            if (stem_boundary(t, pos, end, stem, nonliteral) && (!first || pos < first)) { first = pos; found = stem; break }
            offset = pos
        }
        if (stem == ".kube/") {
            pos = index(t, ".kube")
            if (pos && (pos + 5 > length(t) || substr(t, pos + 5, 1) ~ /^[ \t\n;|&]$/) && (!first || pos < first)) { first = pos; found = stem }
        }
    }
    if (mode != "resolved" && t ~ /[*?[(~^]/) {
        for (p = 1; p <= length(t) && (!first || p < first); p++) {
            candidate = substr(t, p, 1)
            for (k = 1; k <= nstem; k++) {
                stem = STEM[k]
                if (credential_filter && stem ~ /^credentials?$/) continue
                if (candidate != substr(stem, 1, 1) && candidate !~ /[*?[(@+!~^]/) continue
                # Test-filter values are data; other programs can match globs across path separators.
                if (stem == "run/secrets" && test_filter && nonliteral != "expanding" && !index(t, "/")) continue
                end = stem_units(t, p, stem, ends)
                if (end && stem_boundary(t, p, end, stem, nonliteral)) { first = p; found = stem; break }
            }
        }
    }
    return found
}
function literal_word(w, m,    k, c, mk) {
    for (k = 1; k <= length(w); k++) {
        c = substr(w, k, 1); mk = tolower(substr(m, k, 1))
        if (mk == "c" || (c == "$" && mk != "l") || (mk == "u" && (c ~ /[*?[()]/ || glob_negation(w, k)))) return 0
    }
    return !(substr(w, 1, 1) == "~" && substr(w, 2, 1) != "/")
}
# RP records only exempt regex text. Other option values are skipped while locating the pattern, not while scanning stems.
# With any -e or -f there is no implicit pattern operand. Attached patterns exempt only their suffix.
function search_exclusion(b, key, value) {
    return b == "rg" ? key ~ /^--(glob|iglob)$/ && value ~ /^!./ : b ~ /^(grep|egrep|fgrep)$/ && key ~ /^--exclude(-dir)?$/
}
function regex_flag(w) {
    return w ~ /^--(ignore-case|no-ignore-case|word-regexp|line-regexp|fixed-strings|basic-regexp|extended-regexp|perl-regexp|invert-match|line-number|no-line-number|count|files-with-matches|files-without-match|only-matching|quiet|silent|text|binary|no-messages|with-filename|no-filename|heading|no-heading|no-ignore|hidden|no-hidden|recursive|help|version|color|colour)$/
}
function regex_value(w) {
    return w ~ /^--(file|glob|iglob|include|exclude|exclude-dir|type|type-not|type-add|type-clear|max-count|max-depth|maxdepth|max-filesize|encoding|engine|pre|pre-glob|sort|sortr|threads|replace|label|directories|colors|after-context|before-context|context|ignore-file|path-separator|hostname-bin)$/
}
function regex_short_flag(b, c) {
    return c ~ /^[EFGPivwxcnNlLoqsaHIhVzuUSyZ0]$/ || (c == "." && b == "rg") || (c == "f" && b == "ag") || (c ~ /^[rRT]$/ && b != "rg")
}
function regex_slots(A, s, n,    b, k, j, w, c, explicit, ended, attached, uncertain, key, eq) {
    delete RP; delete ROPER; delete RKEY; delete RINDEX; delete ROFF; regex_input = 0; regex_short = ""
    b = base(A[s])
    if (A[s] == "git" && A[s + 1] == "grep") { s++; b = "grep" }
    if (b !~ /^(grep|egrep|fgrep|rg|ag)$/) return
    for (k = s + 1; k <= n; k++) {
        w = A[k]
        if (w ~ /^[0-9]*[<>]/ && tolower(substr(mask_of(A, k), 1, 1)) == "u") {
            if (w ~ /^[0-9]*</) regex_input = 1
            if (w ~ /^[0-9]*[<>]+&?-?$/) k++
            continue
        }
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && w ~ /^--/) {
            eq = index(w, "="); key = eq ? substr(w, 1, eq - 1) : w
            RKEY[k] = key
            if (w ~ /^--(regexp|file)(=|$)/) explicit = 1
            if (w ~ /^--regexp=/) RP[k] = eq
            else if (w == "--regexp") RP[++k] = -1
            else if (eq) {
                RINDEX[k] = k; ROFF[k] = eq
                if (search_exclusion(b, key, substr(w, eq + 1))) RP[k] = eq
            } else if (regex_value(w)) {
                RINDEX[k] = k + 1; k++
                if (search_exclusion(b, key, A[k])) RP[k] = -1
            }
            continue
        }
        if (!ended && w ~ /^-./) {
            for (j = 2; j <= length(w); j++) {
                c = substr(w, j, 1)
                if (c == "e" || (c == "f" && b != "ag")) explicit = 1
                if (regex_short_flag(b, c)) regex_short = regex_short c
                else {
                    if (!index("efgGtTmABCjdDrME", c)) uncertain = 1
                    attached = (j < length(w))
                    if (c == "e") { if (attached) RP[k] = j; else RP[++k] = -1 }
                    else if (b == "rg" && c == "g") {
                        RKEY[k] = "--glob"; RINDEX[k] = attached ? k : k + 1; ROFF[k] = attached ? j : 0
                        if (substr(A[RINDEX[k]], ROFF[k] + 1) ~ /^!./) RP[RINDEX[k]] = attached ? j : -1
                        if (!attached) k++
                    } else if (!attached) k++
                    break
                }
            }
            continue
        }
        ROPER[k] = 1
    }
    if (!explicit && !uncertain) for (k = s + 1; k <= n; k++) if (k in ROPER) { RP[k] = -1; delete ROPER[k]; break }
}
function shell_quote(w,    k, c, out) {
    out = "\047"
    for (k = 1; k <= length(w); k++) {
        c = substr(w, k, 1)
        out = out (c == "\047" ? "\047\\\047\047" : c)
    }
    return out "\047"
}
function directory_operand(w,    path) {
    if (w ~ /\/$/ || w == "." || w == "..") return 1
    path = w
    if (path ~ /^~\//) path = ENVIRON["HOME"] substr(path, 2)
    if (path !~ /^\//) path = ENVIRON["GS_CWD_FALLBACK"] "/" path
    return system("test -d " shell_quote(path)) == 0
}
function without_trailing_slashes(w) {
    if (w !~ /[^\/]/) return w
    sub(/(\/|\/\.)+$/, "", w)
    return w == "" ? "/" : w
}
function bare_token_name(b) { return b ~ /^\.?tokens?$/ }
# Only probe a literal directory operand of a simple command, not shell-generated paths.
function token_directory(w,    path, leaf, cmd, status) {
    if (filter_compound || nwrap || qi != 1 || w !~ /^[A-Za-z0-9_.\/-]+$/) return 0
    path = without_trailing_slashes(w); leaf = base(path)
    if (!token_name(leaf) || token_ok(tolower(path), leaf)) return 0
    if (w !~ /^\// && (ENVIRON["GS_CWD"] !~ /^\// || ncd != 1 || cwd_at(1) != ENVIRON["GS_CWD"])) return 0
    if (!(path in TOKEN_DIRECTORY_PROBES)) {
        if (++token_directory_probes > 16) return 2
        cmd = "NODE_OPTIONS= NODE_PATH= node -e " shell_quote(ENVIRON["GS_TOKEN_DIRECTORY_PROGRAM"]) " -- " \
            shell_quote(ENVIRON["GS_CWD"]) " " shell_quote(path) " " shell_quote(token_name_pattern()) " " \
            shell_quote(code_name_pattern()) " >/dev/null 2>&1"
        TOKEN_DIRECTORY_PROBES[path] = system(cmd)
    }
    status = TOKEN_DIRECTORY_PROBES[path]
    if (status == 1) return 0
    # Bare token and GitHub token directories can themselves be credential stores.
    return status != 0 || bare_token_name(leaf) || leaf == "github_token" ? 2 : 1
}
# Keep the legacy literal-shape exception for the broad stem scan: it also sees non-path
# data and safe names such as .env.example. The option gate classifies operands separately.
function metadata_shape(A, M, n,    k, j, c, mk) {
    if (A[1] != "ls" && A[1] != "stat") return 0
    for (k = 1; k <= n; k++) for (j = 1; j <= length(A[k]); j++) {
        c = substr(A[k], j, 1); mk = tolower(substr(M[k], j, 1))
        if (mk == "c" || (c == "$" && mk != "l")) return 0
    }
    return 1
}
function metadata_reader(b) { return b == "ls" || b == "stat" || b == "test" || b == "[" }
function metadata_literal_word(w, m, translated) { return !translated && !copy_word_expands(w, m) }
# A pattern anchored by a literal first character other than `-` cannot supply an option.
# zsh single-alternative groups such as `.(e)nv` stay admitted; a trailing `)` (a zsh glob
# qualifier, which can run code) and extended-glob operators are not. Braces expand before
# globbing, so a group next to a brace could end an expanded word: refuse that combination.
function metadata_anchored(w, m, translated) {
    if (anchored_copy_pattern(w, m, translated)) return 1
    if (translated || m !~ /^[uUdDlL]+$/ || w ~ /\)$/ || index(w, "(") && index(w, "{")) return 0
    return w ~ /^[a-zA-Z0-9_.\/][][a-zA-Z0-9_.*?,\/(){}-]*$/
}
function metadata_test(A, s, n, b,    k) {
    k = s + 1
    if (b == "[") { if (A[n] != "]") return 0; n-- }
    if (A[k] == "!") k++
    if (n == k + 1) return A[k] ~ /^-[abcdefghkLNOprSsuwxGnz]$/
    if (n == k + 2) return A[k + 1] ~ /^(-ef|-nt|-ot|=|==|!=)$/
    return n == k && A[k] !~ /^-/
}
function metadata_long_flag(b, w) {
    if (b == "stat") return w ~ /^--(file-system|terse)$/
    return w ~ /^--(all|almost-all|author|classify|directory|file-type|full-time|human-readable|inode|literal|numeric-uid-gid|reverse|size)$/ || w ~ /^--colou?r(=(always|auto|never))?$/
}
# All words are checked even after a path (GNU option permutation) or -- (no proof
# against option-shaped expansion). A separate stat format is exactly one inert word.
function metadata_options(A, M, X, s, n, b,    k, w, m, ended, flag) {
    if (X[s]) return 0
    for (k = s + 1; k <= n; k++) {
        w = A[k]; m = M[k]
        if (!metadata_literal_word(w, m, X[k])) {
            if (b == "test" || b == "[" || !metadata_anchored(w, m, X[k])) return 0
        }
        if (b == "test" || b == "[" || w !~ /^-./) continue
        if (ended) {
            # BSD stat can consume -- as the format for -f. Do not rely on it
            # to make a later dash-leading word inert across implementations.
            if (b == "stat") return 0
            continue
        }
        if (w == "--") { ended = 1; continue }
        if (b == "stat" && (w ~ /^--(format|printf)(=|$)/ || w ~ /^-[fnqrsx]*c/)) {
            if (w ~ /^--[^=]+=/ || (w !~ /^--/ && index(w, "c") < length(w))) continue
            # BSD -f can consume this option itself; a separate format that
            # looks like an option would then be interpreted as such.
            if (++k > n || A[k] ~ /^-./ || !metadata_literal_word(A[k], M[k], X[k])) return 0
            continue
        }
        # An attached BSD format (-f%z) is inert; GNU stat rejects -% as an invalid option.
        if (b == "stat" && w ~ /^-[nqrstx]*f%/) continue
        flag = b == "ls" ? w ~ /^-[1@aAbBcCdeFfGghiklmnopqQrsStuUvx]+$/ : w ~ /^-[fnqrstx]+$/
        if (!flag && !metadata_long_flag(b, w)) return 0
    }
    return b == "test" || b == "[" ? metadata_test(A, s, n, b) : 1
}
# Filename metadata must not exempt verbose/patch modes that print file contents. Staging
# is limited to proven directories; credential-file operands retain the literal-read rule.
function git_metadata(words, count,    subcommand, k, w, ended, summary) {
    subcommand = words[2]
    if (subcommand !~ /^(status|diff|add)$/) return 0
    for (k = 3; k <= count; k++) {
        w = words[k]
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && w ~ /^-/) {
            if (subcommand == "status" && w ~ /^(-s|-b|-sb|-bs|--short|--branch|--porcelain(=v[12])?)$/) continue
            if (subcommand == "diff") {
                if (w ~ /^(--stat|--numstat|--shortstat|--name-only|--name-status)$/) { summary = 1; continue }
                if (w ~ /^(--cached|--staged|--no-color)$/) continue
            }
            if (subcommand == "add" && w ~ /^(-A|-u|-v|--all|--update|--verbose)$/) continue
            return 0
        }
        if (subcommand == "add" && !directory_operand(w)) return 0
    }
    return subcommand != "diff" || summary
}
# Path-only Git operations do not turn credential vocabulary into a secret filename.
# Exempt only plain relative paths or one-colon object specs with a simple ref.
# Never interpret complex Git grammar; keep the original operand for conservative checks.
function git_path_kind(w, pathspec, repo_only, local_add, root,    parts, count, k, kind, path, allowed, option, directory, token_dir, source_leaf, plain_path, addressed, raw) {
    option = w ~ /^-/
    if (option) {
        kind = sensitive_path(w)
        if (kind != "") return kind
    }
    if (w ~ /^--[^=]*=/) sub(/^--[^=]*=/, "", w)
    else if (w ~ /^-[A-Za-z].+/) sub(/^-[A-Za-z]=?/, "", w)
    count = split(w, parts, ":")
    path = w
    allowed = !option && count == 1
    if (!option && !pathspec && count == 2 && parts[1] ~ /^[A-Za-z0-9_.\/-]+([~^][0-9]+)?$/) {
        path = parts[2]
        allowed = 1
    }
    allowed = allowed && path ~ /^[A-Za-z0-9_.\/-]+$/ && path !~ /^\// && path !~ /(^|\/)\.\.(\/|$)/
    if (repo_only && !allowed) return "an operand outside the Git path allowlist"
    if (allowed) w = path
    raw = w; w = without_trailing_slashes(w); addressed = join_path(root, w)
    directory = allowed && base(w) == "credentials" && tolower(addressed) !~ /(^|\/)\.aws\/credentials$/ && directory_operand(join_path(root, raw))
    plain_path = !option && w ~ /^[A-Za-z0-9_.\/-]+$/
    if (local_add && plain_path) token_dir = token_directory(addressed)
    kind = sensitive_path(raw, token_dir)
    if (kind == "" && w != raw) kind = sensitive_path(w, token_dir)
    if (kind == "" && root != "") kind = sensitive_path(join_path(root, raw), token_dir)
    if (kind == "" && root != "" && w != raw) kind = sensitive_path(addressed, token_dir)
    if (kind != "" && !(directory && kind == "a credentials file")) return kind
    source_leaf = plain_path && (code_file(base(w)) || build_file(base(w)))
    # Inspect every component without guessing where unsupported revision/pathspec syntax ends.
    count = split(w, parts, /[\/:]/)
    for (k = 1; k <= count; k++) {
        if ((k == count && index(w, ":") == 0) || (k < count && tolower(parts[k]) == "credentials")) continue
        kind = sensitive_path(parts[k], k < count && (source_leaf || (token_dir == 1 && !bare_token_name(base(parts[k])))))
        # Preserve the conservative Git check for non-source content in token directories.
        if (kind == "a token file" && k < count && plain_path) return "a token directory"
        if (kind != "") return kind
    }
    if (token_dir == 2) return "a token directory"
    if (!allowed && stem_scan(w, "raw") != "") return "a protected Git operand"
    return ""
}
function join_path(dir, w) { return dir == "" || w ~ /^\// ? w : dir "/" w }
# Keep .. and symlink components in filesystem order. Git applies all -C switches first,
# then interprets the explicit work tree and Git directory relative to the resulting cwd.
function git_options(A, M, s, n,    k, w, m, option, value, eq, cwd, tree) {
    GIT_CWD = GIT_ROOT = GIT_DIR = ""
    for (k = s + 1; k <= n && A[k] ~ /^-/; k++) {
        w = A[k]; m = M[k]; option = w; value = ""
        if (expands(w, m)) return 0
        if (w ~ /^(-C|-c|--git-dir|--work-tree|--namespace|--attr-source|--super-prefix)$/) {
            if (++k > n || expands(A[k], M[k])) return 0
            value = A[k]
        } else if (w ~ /^--(git-dir|work-tree|namespace|attr-source|super-prefix)=/) {
            eq = index(w, "="); option = substr(w, 1, eq - 1); value = substr(w, eq + 1)
        } else if (w ~ /^-[Cc]./) { option = substr(w, 1, 2); value = substr(w, 3) }
        else if (w == "--") { k++; break }
        else if (w ~ /^(-p|-P|--(no-pager|paginate|bare|no-replace-objects|no-lazy-fetch|no-optional-locks|no-advice|(literal|no-literal|glob|noglob|icase)-pathspecs))$/) continue
        else if (w ~ /^(-h|-v|--(help|version|exec-path|html-path|man-path|info-path))$/ || w ~ /^--list-cmds=/) return n + 1
        else return 0
        if (option ~ /^(-C|--(work-tree|git-dir))$/ && value ~ /^[~+-]/) return 0
        if (option == "-C" && value != "") cwd = join_path(cwd, value)
        if (option == "--work-tree") tree = value
        if (option == "--git-dir") GIT_DIR = value
        if (option == "-c" && tolower(value) ~ /^(core\.worktree|include(if)?\.)/) return 0
    }
    if (k <= n && expands(A[k], M[k])) return 0
    GIT_CWD = cwd
    GIT_ROOT = tree == "" ? cwd : join_path(cwd, tree)
    return k
}
function git_paths(A, M, n,    k, s, ended, pathspec) {
    if (A[1] != "git") return 0
    s = git_options(A, M, 1, n)
    if (!s || A[s] !~ /^(add|checkout|restore|rm|mv|diff|log|show)$/) return 0
    for (k = s + 1; k <= n; k++) {
        if (expands(A[k], M[k]) || !literal_word(A[k], M[k]) || A[k] ~ /[*?\[]/) return 0
        if (!ended && A[k] == "--") { ended = 1; continue }
        if (!ended && A[s] == "diff" && A[k] ~ /^--no-index($|=)/) return 0
        pathspec = ended || A[s] ~ /^(add|checkout|restore|rm|mv)$/
        # Options are checked for sensitive values but are never positional path exemptions.
        if (git_path_kind(A[k], pathspec, A[k] !~ /^-/, A[s] == "add", GIT_ROOT) != "") return 0
    }
    return s
}
# Allowlist: a leading NAME=VALUE assignment is admitted before an allowlisted shape only when the name is not
# one that changes how a program loads, resolves or runs, and the value is plain literal text naming no protected
# file. A value is never expanded here, so it cannot select what the command reads.
function safe_assign(w, m,    k, name, value) {
    k = index(w, "=")
    if (k < 2 || length(m) != length(w)) return 0
    name = substr(w, 1, k - 1); value = substr(w, k + 1)
    if (name !~ /^[A-Z][A-Z0-9_]*$/) return 0
    # Explicit list of presentation and locale names only; every other name, including any tool or loader
    # configuration variable, is refused.
    if (name !~ /^(NO_COLOR|FORCE_COLOR|CLICOLOR|CLICOLOR_FORCE|CI|COLUMNS|LINES|TZ|LANG|LC_ALL)$/) return 0
    if (value !~ "^[A-Za-z0-9_.,:@%+/-]*$") return 0
    return stem_scan(value, "raw") == ""
}
# Allowlist: a quoted value of a message or title option of `git commit` or `gh pr|issue create|edit|comment`
# is data, because the shell never runs it as a command and these commands only publish it. The value must be
# quoted throughout and free of expansion; command and backtick substitutions are already queued as nested
# commands and refuse the whole command. Path-valued options (-F, --file, --body-file, -C) are not in the
# table, so naming a protected file through them is still refused. Fills MDATA with the data word positions.
function data_value(w, m) {
    if (w == "" || length(m) != length(w)) return 0
    if (m !~ /[uUcC]/ && !expands(w, m)) return 1
    return w !~ /^-/ && literal_word(w, m) && stem_scan(w, "raw") == ""
}
function data_option(w, m, nextw, nextm, k,    eq) {
    if (w ~ /^(-m|--message|--title|-t|--body|-b)$/) { if (!data_value(nextw, nextm)) return 0; MDATA[k + 1] = 1; return 2 }
    eq = index(w, "=")
    if (w ~ /^--(message|title|body)=/ && data_value(substr(w, eq + 1), substr(m, eq + 1)) && substr(m, 1, eq) !~ /[cC]/) { MDATA[k] = 1; return 1 }
    return 0
}
function plain_value(w, m) { return w != "" && w !~ /^-/ && literal_word(w, m) && stem_scan(w, "raw") == "" }
function data_shape(A, M, n,    k, step, w, numbers) {
    delete MDATA
    if (A[1] == "git" && A[2] == "commit") {
        for (k = 3; k <= n; k++) {
            w = A[k]
            if (w ~ /^(-a|--all|-s|--signoff|-q|--quiet|-v|--verbose|-n|--no-verify|--allow-empty|--no-edit)$/) continue
            if (w ~ /^-[asqnv]+m$/) { if (!data_value(A[k + 1], M[k + 1])) return 0; MDATA[++k] = 1; continue }
            step = data_option(w, M[k], A[k + 1], M[k + 1], k)
            if (step == 0 || (w ~ /^(-t|--title|-b|--body|--title=.*|--body=.*)$/)) return 0
            k += step - 1
        }
        return 1
    }
    if (A[1] != "gh" || A[2] !~ /^(pr|issue)$/ || A[3] !~ /^(create|edit|comment)$/) return 0
    for (k = 4; k <= n; k++) {
        w = A[k]
        if (w ~ /^(--draft|--fill|--no-maintainer-edit)$/) continue
        if (w ~ /^[0-9]+$/ && !numbers++) continue
        if (w ~ /^(--base|-B|--head|-H|--label|-l|--assignee|-a|--repo|-R|--milestone|--reviewer|-r|--project|-p)$/) {
            if (!plain_value(A[k + 1], M[k + 1])) return 0
            k++; continue
        }
        step = data_option(w, M[k], A[k + 1], M[k + 1], k)
        if (step == 0 || w ~ /^(-m|--message|--message=.*)$/) return 0
        k += step - 1
    }
    return 1
}
function literal_shape(A, M, X, n,    k, j, b, words, count, pattern, ended, w, paths, flags, m) {
    if (git_paths(A, M, n)) return 1
    if (metadata_shape(A, M, n) || (A[1] == "[" && metadata_options(A, M, X, 1, n, "["))) return 1
    if (data_shape(A, M, n)) return 1
    for (k = 1; k <= n && is_assign(A[k]); k++) if (!safe_assign(A[k], M[k])) return 0
    if (k > 1 && k <= n) {
        delete SA; delete SM; delete SX
        for (m = 0; k <= n; k++) { SA[++m] = A[k]; SM[m] = M[k]; SX[m] = X[k] }
        return literal_shape(SA, SM, SX, m)
    }
    delete words
    for (k = 1; k <= n; k++) {
        if (is_assign(A[k]) || !literal_word(A[k], M[k])) return 0
        resolve(A[k], M[k])
        for (j = 1; j <= nalt; j++) {
            if (has_sentinel(ALT[j])) return 0
            words[++count] = ALT[j]
        }
    }
    b = words[1]
    if (b == "git" && git_metadata(words, count)) return 1
    if (b == "git" && words[2] == "ls-files") {
        for (k = 3; k <= count; k++) {
            w = words[k]
            if (!ended && w == "--") { ended = 1; continue }
            if (!ended && w ~ /^-/ && w !~ /^(-s|--stage|--debug)$/) return 0
        }
        return 1
    }
    if (b ~ /\// || b !~ /^(cat|head|tail|less|more|wc|grep|egrep|fgrep|rg|ls|stat|test|cp)$/) return 0
    if (b ~ /^(ls|stat|test)$/) return 1
    if (b == "cp") return count == 3 && words[2] !~ /^-/ && words[3] !~ /^-/ && sensitive_path(words[2]) == ""
    pattern = (b ~ /^(grep|egrep|fgrep|rg)$/)
    regex_slots(words, 1, count)
    for (k = 2; k <= count; k++) {
        w = words[k]
        if (k in RP) { if (RP[k] < 0) continue; w = substr(w, 1, RP[k]) }
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && w ~ /^-./) {
            if (pattern) {
                if (w == "-e" || w == "--regexp" || w == "--regexp=") continue
                if (w ~ /^--/) {
                    if (w == "--recursive" || !regex_flag(w)) return 0
                } else {
                    flags = substr(w, 2)
                    if (flags ~ /[rR]/) return 0
                    for (j = 1; j <= length(flags); j++) if (!regex_short_flag(b, substr(flags, j, 1)) && !(substr(flags, j, 1) == "e" && (k in RP))) return 0
                }
            }
            if (stem_scan(w, "raw") != "") return 0
            continue
        }
        if (sensitive_path(w) != "") return 0
        if (pattern && (k in ROPER)) {
            paths++
            if (b == "rg" && directory_operand(w)) return 0
        }
    }
    return b != "rg" || paths > 0
}
# Every character that can come from command output, directly or through a parameter expansion holding it, is a wildcard.
function output_wild(w, m,    k, j, x, depth, found, r, span) {
    delete span
    for (k = 1; k <= length(w); k++) {
        if (substr(w, k, 2) != "$" "{" || tolower(substr(m, k, 1)) == "l") continue
        depth = 0; found = 0
        for (j = k + 1; j <= length(w); j++) {
            if (tolower(substr(m, j, 1)) == "c") found = 1
            else if (substr(w, j, 1) == "{") depth++
            else if (substr(w, j, 1) == "}" && --depth == 0) break
        }
        if (found) for (x = k; x <= j; x++) span[x] = 1
    }
    for (k = 1; k <= length(w); k++) r = r ((k in span) || tolower(substr(m, k, 1)) == "c" ? "*" : substr(w, k, 1))
    return r
}
# Unquoted output can also split into several words: scan each suffix that starts at output text.
function split_scan(w, m,    k, r, hit) {
    r = output_wild(w, m)
    for (k = 1; k <= length(r); k++) {
        if (substr(r, k, 1) != "*" || substr(r, k + 1, 1) == "*") continue
        hit = stem_scan(substr(r, k), "raw", "expanding"); if (hit != "") return hit
        if (substr(r, k + 1, 1) !~ /^[\/]?$/) { hit = stem_scan("." substr(r, k), "raw", "expanding"); if (hit != "") return hit }
    }
    return ""
}
# Admit only print/substitution scripts without secondary commands, execution or file writes.
function safe_sed_script(p,    delimiter, i, c, spans) {
    if (p ~ /^([0-9]+(,([0-9]+|\$))?|\$)?p$/) return 1
    if (substr(p, 1, 1) != "s" || length(p) < 4) return 0
    delimiter = substr(p, 2, 1)
    if (delimiter ~ /[A-Za-z0-9\\ \t\n]/) return 0
    for (i = 3; i <= length(p); i++) {
        c = substr(p, i, 1)
        if (c == "\n") return 0
        if (c == "\\") { if (++i > length(p) || substr(p, i, 1) == "\n") return 0; continue }
        if (c == delimiter && ++spans == 2) return substr(p, i + 1) ~ /^[gpI0-9]*$/
    }
    return 0
}
function sed_slots(A, s, n,    i, w, program, explicit, ended, scripts) {
    delete SED_DATA
    for (i = s + 1; i <= n && A[i] != "--"; i++) if (A[i] ~ /^(-e|--expression)(=|$)/ || A[i] ~ /^-e./) explicit = 1
    for (i = s + 1; i <= n; i++) {
        w = A[i]
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && (w ~ /^-[nEr]+$/ || w ~ /^--(quiet|silent|regexp-extended)$/)) continue
        if (!ended && (w == "-e" || w == "--expression")) { if (++i > n) return 0; program = A[i] }
        else if (!ended && w ~ /^(-e.|--expression=)/) { program = w; sub(/^(-e|--expression=)/, "", program) }
        else if (!ended && w ~ /^-/) return 0
        else if (!explicit && !scripts) program = w
        else continue
        if (!safe_sed_script(program)) return 0
        SED_DATA[i] = 1; scripts++
    }
    return scripts > 0
}
# Only fully modeled literal non-readers can distinguish data slots from paths.
function gh_reader_bundle(A, i, n,    j, flag) {
    for (j = 2; j <= length(A[i]); j++) {
        flag = substr(A[i], j, 1)
        if (flag ~ /^[icwd]$/) continue
        if (flag != "q" && flag != "t") return 0
        DATA[i] = 1
        if (j == length(A[i])) { if (++i > n) return 0; DATA[i] = 1 }
        return i
    }
    return i
}
function nonreader(A, M, n,    i, w, first, read, nexti) {
    delete DATA
    for (i = 1; i <= n; i++) if (expands(A[i], M[i]) || index(A[i], "`") || A[i] ~ /^</) return 0
    first = tolower(base(A[1]))
    if (first == "sed") {
        if (!sed_slots(A, 1, n)) return 0
        for (i in SED_DATA) DATA[i] = 1
        return 1
    }
    if (first == "dotnet") return A[2] ~ /^(test|build)$/
    if (first == "git" && A[2] == "clone") {
        for (i = 3; i <= n; i++) if (A[i] ~ /^(https?|ssh|git):\/\// || A[i] ~ /^git@/) DATA[i] = 1
        return 1
    }
    if (first == "shellcheck") return 1
    if (first == "find") {
        for (i = 2; i <= n; i++) {
            w = A[i]
            if (w ~ /^>/) { if (w == ">" || w == ">>") i++; continue }
            if (w ~ /^-(name|iname|path|regex|wholename)$/) { if (++i > n) return 0; DATA[i] = 1; continue }
            if (w ~ /^-(maxdepth|mindepth)$/) { if (++i > n || A[i] !~ /^[0-9]+$/) return 0; DATA[i] = 1; continue }
            if (w ~ /^-/ && w !~ /^-(print|print0|type|L|P|H)$/) return 0
            if (w == "-type") { if (++i > n || A[i] !~ /^[bcdflps]$/) return 0 }
        }
        return 1
    }
    if (first != "gh") return 0
    read = A[2] " " A[3]
    if (A[2] != "api" && read !~ /^(repo (view|list)|issue (view|list|status)|pr (view|list|status|diff|checks)|release (view|list)|run (view|list|watch)|search (issues|prs|repos|commits|code))$/) return 0
    for (i = A[2] == "api" ? 3 : 4; i <= n; i++) {
        w = A[i]
        if (w ~ /^>/) { if (w == ">" || w == ">>") i++; continue }
        if (w ~ /^--(jq|template)=/) { DATA[i] = 1; continue }
        if (w ~ /^(--jq|-q|--template|-t)$/) { if (++i > n) return 0; DATA[i] = 1; continue }
        if (w ~ /^(--json|--repo|-R|--limit|-L|--hostname|--header|-H)$/) { if (++i > n) return 0; DATA[i] = 1; continue }
        if (A[2] == "api" && w ~ /^(--method|-X)$/) { if (++i > n || A[i] !~ /^(GET|HEAD)$/) return 0; continue }
        if (w ~ /^-[^-]/) { nexti = gh_reader_bundle(A, i, n); if (!nexti) return 0; i = nexti; continue }
        if (w ~ /^-/ && w !~ /^(--paginate|--slurp|--include|--silent|--log|--log-failed|--web)$/) return 0
        if (A[2] != "api") DATA[i] = 1
    }
    return 1
}
# Relative operands resolve against every directory the command may run in. A cd or pushd that
# fails leaves the shell where it was, so every directory reached so far stays a candidate. The
# candidates are tracked lexically, as the shell's logical cd does; a physical directory change
# (cd -P, set -P, an env -C value with ..) can diverge from that, so it is not modeled but refused.
function add_link_dir(dir) {
    if (dir !~ /^\// || (dir in LINK_SEEN)) return
    if (nlink_dir >= 17) { link_overflow = 1; return }
    LINK_SEEN[dir] = 1; LINK_DIR[++nlink_dir] = dir
}
function add_link_candidate(CAND, CAND_SEEN, count, dir) {
    if (dir in CAND_SEEN) return count
    if (count >= 16) { link_candidates_overflow = 1; return count }
    CAND_SEEN[dir] = 1; CAND[++count] = dir
    return count
}
function note_link_wrap(w) {
    LINK_WRAP[++nlink_wrap] = w
    if (w ~ /(^|\/)\.\.(\/|$)/) link_physical = 1
}
function note_link_dirs(    d) {
    for (d = 1; d <= ncd; d++) add_link_dir(CWD[d])
    for (d = 1; d <= nlink_possible; d++) add_link_dir(LINK_POSSIBLE[d])
    nlink_wrap = 0
}
# The first unquoted redirection operator in a word (set LINK_OP_AT and LINK_OP_LEN); quoted characters
# before it, such as a quoted digit, stay a separate argument while the operator still redirects.
function link_operator(w, m,    i, c) {
    if (length(m) != length(w)) return 0
    for (i = 1; i <= length(w); i++) {
        c = substr(w, i, 1)
        if ((c != "<" && c != ">" && c != "&") || tolower(substr(m, i, 1)) != "u") continue
        if (!match(substr(w, i), /^(<>|>>|>\||&>>|&>|<|>)/)) continue
        if (tolower(substr(m, i, RLENGTH)) !~ /^u+$/) continue
        LINK_OP_AT = i; LINK_OP_LEN = RLENGTH
        return 1
    }
    return 0
}
function add_link_word(OP, ABS, nop, w) {
    if (relative_link_word(w)) OP[++nop] = w
    else ABS[++ABS[0]] = w
    return nop
}
function relative_link_word(w) {
    if (w ~ /^--/) return 0
    if (w ~ /^-./) w = substr(w, 3)
    return w != "" && w !~ /^\//
}
# Redirections open in the caller's directory before env changes it, so they resolve against the
# directories reached so far. Command operands resolve where the command runs: with env -C, each
# value on its own and the chain, since implementations differ on whether repeated values chain or
# the last one wins. Absolute operands resolve the same everywhere and are checked once.
function check_links(A, n,    d, j, k, w, m, before, pending_redirect, chained, nabs, nop, nredir, ABS, OP, REDIR, ncall, CALLER, CALLER_SEEN, nrun, RUN, RUN_SEEN) {
    if (ENVIRON["GS_CWD"] == "") return
    # A plain command name is found on PATH, not in the working directory. Every other word is an
    # operand of the run directory; one that follows an unquoted redirection operator is opened by
    # the shell in the caller's directory as well.
    k = (A[1] ~ /^[[:alnum:]_.+-]+$/ && A[1] !~ /^-/) ? 2 : 1
    for (; k <= n; k++) {
        nop = add_link_word(OP, ABS, nop, A[k])
        if (k > 1 && pending_redirect && relative_link_word(A[k])) REDIR[++nredir] = A[k]
        pending_redirect = 0
        # Split the word at each unquoted operator: the text before it is an argument (or a file
        # descriptor), the text after it is opened by the shell in the caller's directory.
        w = A[k]; m = WM[k]
        while (link_operator(w, m)) {
            before = substr(w, 1, LINK_OP_AT - 1)
            if (before != "" && before !~ /^[0-9]+$/) nop = add_link_word(OP, ABS, nop, before)
            w = substr(w, LINK_OP_AT + LINK_OP_LEN); m = substr(m, LINK_OP_AT + LINK_OP_LEN)
            if (w == "") { pending_redirect = 1; break }
            nop = add_link_word(OP, ABS, nop, w)
            if (relative_link_word(w)) REDIR[++nredir] = w
        }
    }
    nabs = ABS[0] + 0; delete ABS[0]
    if (nabs > 0) check_links_in(ABS, nabs, LINK_DIR[1])
    if (nop + nredir == 0) return
    if (link_physical) {
        report("a physical directory change hides where symbolic links resolve", "run the read from its own directory with literal paths, without cd -P, set -P or env -C ..")
        return
    }
    link_candidates_overflow = link_overflow
    for (d = 1; d <= nlink_dir && !link_candidates_overflow; d++) {
        if (nredir > 0) ncall = add_link_candidate(CALLER, CALLER_SEEN, ncall, LINK_DIR[d])
        if (nop == 0) continue
        if (nlink_wrap == 0) { nrun = add_link_candidate(RUN, RUN_SEEN, nrun, LINK_DIR[d]); continue }
        chained = LINK_DIR[d]
        for (j = 1; j <= nlink_wrap; j++) {
            nrun = add_link_candidate(RUN, RUN_SEEN, nrun, literal_directory(LINK_WRAP[j], LINK_DIR[d]))
            chained = literal_directory(LINK_WRAP[j], chained)
            nrun = add_link_candidate(RUN, RUN_SEEN, nrun, chained)
        }
    }
    if (link_candidates_overflow) {
        report("too many possible working directories to check symbolic links", "run the read from its own directory with literal paths, without chained cd, pushd or env -C")
        return
    }
    for (d = 1; d <= ncall; d++) check_links_in(REDIR, nredir, CALLER[d])
    for (d = 1; d <= nrun; d++) check_links_in(OP, nop, RUN[d])
}
function check_links_in(A, n, dir,    k, cmd, line, kind) {
    cmd = "bash -c " shell_quote(ENVIRON["GS_LINK_PROGRAM"]) " guard-links " shell_quote(dir)
    for (k = 1; k <= n; k++) cmd = cmd " " shell_quote(A[k])
    while ((cmd | getline line) > 0) {
        kind = substr(line, 1, 2) == "P:" ? sensitive_path(substr(line, 3)) : "an unresolved link target"
        if (kind != "") report("a symbolic link resolves to " kind, "name the real non-credential file; do not read a protected file through a link")
    }
    if (close(cmd) != 0) report("link resolution failed", "name the real non-credential file")
}
# Prove the entire program is a projection of inert object-literal data. Only this shape
# can treat its call parentheses as JavaScript syntax rather than as possible shell globs.
function literal_object_keys(A, M, n) {
    return n == 3 && A[1] == "node" && A[2] == "-e" && M[1] == "uuuu" && M[2] == "uu" && M[3] ~ /^l+$/ &&
        A[3] ~ /^[ \t]*console\.log\(Object\.keys\(\{[ \t]*("[A-Za-z_][A-Za-z0-9_]*"[ \t]*:[ \t]*(null|true|false|[0-9]+)[ \t]*(,[ \t]*"[A-Za-z_][A-Za-z0-9_]*"[ \t]*:[ \t]*(null|true|false|[0-9]+)[ \t]*)*)?\}\)\);?[ \t]*$/
}
function end_cmd(    k, m, w, j, hit, exempt, path_git, paths_only, test_filter, mode) {
    flush_word()
    if (nw > 0) {
        note_link_dirs()
        commands++
        delete PROBE_WORDS; PROBE_COUNT = nw
        for (k = 1; k <= nw; k++) {
            PROBE_WORDS[k] = W[k]
            if (word_has_zsh_code_qualifier(W[k], WM[k])) report_zsh_code_qualifier()
            if (zsh_parameter_changes_expansion(W[k], WM[k]))
                report("zsh parameter expansion that generates patterns or re-expands values is not supported", "use a literal value or list files first")
        }
        paths_only = nonreader(W, WM, nw)
        regex_slots(W, 1, nw)
        credential_filter_slots(W, WM, nw)
        path_git = git_paths(W, WM, nw)
        msg_shape = data_shape(W, WM, nw)
        for (k = 1; k <= nw; k++) {
            if (msg_shape && (k in MDATA)) continue
            if (path_git && k > path_git && W[k] !~ /^-/) continue
            if (is_assign(W[k])) set_var(W[k], WM[k])
            if (paths_only && ((k in DATA) || sensitive_path(W[k]) == "")) continue
            exempt = (k in RP) && !WU[k]
            if (exempt && RP[k] < 0) continue
            w = exempt ? substr(W[k], 1, RP[k]) : W[k]
            test_filter = test_filter_option(W[k - 1]) || (w ~ /^--[^=]+=/ && test_filter_option(substr(w, 1, index(w, "=") - 1)))
            mode = (k == 3 && !WT[k] && literal_object_keys(W, WM, nw)) ? "resolved" : "raw"
            hit = stem_scan(w, mode, expands(w, WM[k]) ? "expanding" : 0, test_filter, (k in CF)); if (TAINT == "") TAINT = hit
            # Command output may supply any text, including several names: judge it as an unresolved wildcard.
            if (!exempt && index(WM[k], "c") + index(WM[k], "C") > 0) {
                hit = stem_scan(output_wild(W[k], WM[k]), "raw", "expanding"); if (TAINT == "") TAINT = hit
                if (WU[k]) { hit = split_scan(W[k], WM[k]); if (TAINT == "") TAINT = hit }
            }
            if (!exempt && expands(W[k], WM[k])) {
                resolve(W[k], WM[k])
                for (j = 1; j <= nalt; j++) {
                    w = ALT[j]
                    if (w ~ /[\001\003]/) {
                        gsub(/[\001\003]/, "*", w)
                        hit = stem_scan(w, "raw", "expanding")
                    } else hit = stem_scan(w, "resolved")
                    if (TAINT == "") TAINT = hit
                }
            }
        }
        if (!literal_shape(W, WM, WT, nw)) simple_ok = 0
    }
    m = 0
    for (k = 1; k <= nw; k++) {
        w = W[k]
        if (match(w, /^([0-9]*|&)>[>|]?/) && RLENGTH <= WP[k]) {
            if (RLENGTH == length(w)) k++
            continue
        }
        V[++m] = w; VM[m] = WM[k]; VT[m] = WT[k]
    }
    if (m > 0) { check_inputs(V, 1, m); analyze(V, 1, m) }
    if (nw > 0) check_links(W, nw)
    nwrap = 0
    delete W; delete WP; delete WM; delete WU; delete WT; delete V; delete VM; delete VT; nw = 0
}
function cmdsub(s, i, n,    start, depth, c, j) {
    complex = 1
    start = i; depth = 1
    while (i <= n) {
        c = substr(s, i, 1)
        if (c == "\\") { i += 2; continue }
        if (c == "\047") { j = index(substr(s, i + 1), "\047"); if (j == 0) { i = n + 1; break } i += j + 1; continue }
        if (c == "\"") {
            i++
            while (i <= n && substr(s, i, 1) != "\"") { if (substr(s, i, 1) == "\\") i++; i++ }
            i++; continue
        }
        if (c == "(") depth++
        else if (c == ")") { depth--; if (depth == 0) break }
        i++
    }
    enqueue(substr(s, start, i - start))
    return i + 1
}
# Only skip a simple process-substitution body. Shell constructs such as comments,
# here-docs and case arms can make the apparent first closing parenthesis misleading.
function process_sub_end(s, start,    body, end) {
    body = substr(s, start)
    if (!match(body, /^([A-Za-z0-9_.\/@%+,=: \t-]|\047[^\047\n]*\047|"[^"$`\\\n]*"|\\[^\n])*\)/)) return 0
    end = RLENGTH
    if (substr(body, 1, end - 1) ~ /(^|[ \t])case([ \t]|$)/) return 0
    return start + end - 1
}
# An unquoted here-document delimiter lets the shell run command and backtick substitutions in the body, so
# their text is analyzed like any other command. A quoted delimiter makes the body plain data.
function heredoc_substitutions(body,    i, n, c, j) {
    n = length(body); i = 1
    while (i <= n) {
        c = substr(body, i, 1)
        if (c == "\\") { i += 2; continue }
        if (c == "$" && substr(body, i + 1, 1) == "(") { i = cmdsub(body, i + 2, n); continue }
        if (c == "`") {
            complex = 1
            j = index(substr(body, i + 1), "`")
            if (j == 0) { enqueue(substr(body, i + 1)); break }
            enqueue(substr(body, i + 1, j - 1)); i += j + 1; continue
        }
        i++
    }
}
# Program text fed to an interpreter can read any file, so a body that names a protected file is refused.
# This stays a best-effort text check: the stems below are matched at word boundaries so ordinary program text
# (process.env.NAME, a key property) is not a finding.
function interpreter_hit(body,    t, k, stem, from, p, before, after, kind) {
    t = tolower(body)
    for (k = 1; k <= ninterp; k++) {
        stem = INTERP[k]; from = 1
        while ((p = index(substr(t, from), stem)) > 0) {
            p += from - 1
            before = (p > 1) ? substr(t, p - 1, 1) : ""
            after = substr(t, p + length(stem), 1)
            kind = INTERP_KIND[k]
            # Template filenames and bare properties are not protected file vocabulary. Existing argv
            # taint checks remain independent; process.env.NAME and data.key in heredocs are not reads.
            if (stem == ".env" && substr(t, p + length(stem)) ~ /^\.(example|sample|template|dist|defaults)([^a-z0-9_]|$)/) { from = p + 1; continue }
            if (kind == "env" && before !~ /[]a-z0-9_)]/ && after !~ /[a-z0-9_]/) return stem
            if (kind == "ext" && (after == "\"" || after == "\047" || after == "`")) return stem
            if (kind == "word" && before !~ /[a-z0-9_]/ && after !~ /[a-z0-9_]/) return stem
            if (kind == "path" || kind ~ /^(name|suffix)$/ && after !~ /[a-z0-9_]/) return stem
            from = p + 1
        }
    }
    return ""
}
function interpreter_name(b) {
    return b ~ /^(node(js)?|deno|bun|python[0-9.]*|ruby|perl|php|lua|osascript|pwsh|powershell|dotnet|java|jshell|rscript|tclsh|julia|groovy|tsx|ts-node|bash|sh|zsh|dash|ksh)$/
}
# Match only direct printing forms, not arbitrary uses of the environment object.
function ruby_environment_each(code,    k, params, key, value) {
    if (!sub(/^ENV[.]each[[:space:]]*([{]|do[[:space:]]+)[[:space:]]*[|]/, "", code)) return 0
    k = index(code, "|"); if (!k) return 0
    params = substr(code, 1, k - 1); gsub(/[[:space:]]/, "", params)
    if (params !~ /^[a-zA-Z_][a-zA-Z0-9_]*(,[a-zA-Z_][a-zA-Z0-9_]*)?$/) return 0
    key = params; sub(/,.*/, "", key)
    value = params; sub(/.*,/, "", value)
    code = substr(code, k + 1)
    if (!sub(/^[[:space:]]*(p|pp|puts|print)([[:space:]]+[(]?|[(])[[:space:]]*/, "", code)) return 0
    return code ~ ("^(" key "[[:space:]]*,[[:space:]]*)?" value "[[:space:]]*([)};]|end|$)") ||
        code ~ ("^\"([^\"\\\\]|\\\\.)*#[{][[:space:]]*" value "[[:space:]]*[}]")
}
function perl_environment_dump(code, end,    emit, keys, env, arg, iterator, dumper) {
    # Quoted strings can be print arguments, but not iteration or dump syntax.
    gsub(/"([^"\\]|\\.)*"|\047([^\047\\]|\\.)*\047/, "\"\"", code)
    sub(/^use[[:space:]]+Data::Dumper[[:blank:]]*;[[:space:]]*/, "", code)
    emit = "(print|say|printf)"
    keys = "(sort[[:space:]]+)?keys[[:space:]]+%ENV"
    env = "(%ENV|" keys ")"
    dumper = "(Data::Dumper::)?Dumper[[:space:]]*[(][[:space:]]*\\\\%ENV[[:space:]]*[)]"
    arg = "(" env "|" dumper "|join[[:space:]]*[(][[:space:]]*\"\"[[:space:]]*,[[:space:]]*" keys "[[:space:]]*[)])"
    if (code ~ ("^" emit "([[:space:]]+(for[[:space:]]+)?" arg "|[[:space:]]*[(][[:space:]]*" arg "[[:space:]]*[)])" end)) return 1
    if (code ~ ("^" emit "([[:space:]]+|[(])[^;#\n]+[[:space:]]+for[[:space:]]+" keys end)) return 1
    iterator = "((my[[:space:]]+)?[$][a-zA-Z_][a-zA-Z0-9_]*[[:space:]]*)?"
    return code ~ ("^for(each)?[[:space:]]*" iterator "[(][[:space:]]*" keys "[[:space:]]*[)][[:space:]]*[{][[:space:]]*" emit "([[:space:](;}]|$)")
}
function interpreter_environment_dump(b, code,    env, end) {
    sub(/^[[:space:]]+/, "", code)
    end = "[[:blank:]]*([;#\n]|$)"
    if (b == "perl") return perl_environment_dump(code, end)
    env = "ENV([.](to_h|to_a|to_hash|inspect))?"
    return code ~ ("^(p|pp|puts|print)([[:space:]]+" env "|[[:space:]]*[(][[:space:]]*" env "[[:space:]]*[)])" end) || ruby_environment_each(code)
}
# Inspect only the executable selected after shell wrappers; later script operands are data, not flags.
# Unknown startup switches fail closed when vocabulary is present rather than guessing their arity.
function interpreter_invocation(A, s, n, b,    k, option, code) {
    if (nheredoc > 0) { hd_interp = 1; INLINE = 1 }
    if (b ~ /^(bash|sh|zsh|dash|ksh)$/) return
    for (k = s + 1; k <= n; k++) {
        option = tolower(A[k])
        if (option == "--" || b ~ /^python/ && option ~ /^-m/) return
        if (b ~ /^node(js)?$/ && option == "--test") continue
        if (b == "deno" && option == "eval") { INLINE = 1; return }
        if (b ~ /^(pwsh|powershell)$/ && option ~ /^-(c|command)$/) { INLINE = 1; return }
        if (b == "perl" && A[k] ~ /^-[mM][A-Za-z_]/) { INLINE = 1; continue }
        # The first eval letter ends the switch cluster; any remaining characters are the code.
        code = A[k]
        if (b == "perl" && sub(/^-[a-df-zA-DF-Z]*[eE]/, "", code) || b == "ruby" && sub(/^-[a-df-zA-Z]*e/, "", code)) {
            if (code == "") code = A[k + 1]
            if (interpreter_environment_dump(b, code))
                report(b " one-liner prints the process environment, including credentials", "print only the one non-credential variable you need, e.g. printenv HOME")
        }
        if (b ~ /^python/ && option ~ /^-c/ || b == "php" && option ~ /^-r/ ||
            b ~ /^(node(js)?|bun|ruby|perl|lua|osascript|tsx|ts-node)$/ && option ~ /^-[ep]/ ||
            b ~ /^(node(js)?|bun|tsx|ts-node)$/ && option ~ /^--(eval|print)(=|$)/) { INLINE = 1; return }
        if (option !~ /^-/ || option == "-") return
        if (option ~ /^--(input-type|require|loader|import)$/ || b ~ /^(node(js)?|bun|tsx|ts-node)$/ && option == "-r") { k++; continue }
        if (option ~ /^--(input-type|require|loader|import)=/ || option ~ /^--(no-config|no-warnings|quiet)$/) continue
        INLINE = 1; return
    }
}
function read_heredocs(s, i, n,    h, e, line, cmp, body) {
    for (h = 1; h <= nheredoc; h++) {
        body = ""
        while (i <= n) {
            e = index(substr(s, i), "\n")
            if (e == 0) { line = substr(s, i); i = n + 1 } else { line = substr(s, i, e - 1); i += e }
            cmp = line
            if (HDDASH[h]) sub(/^\t+/, "", cmp)
            if (cmp == HD[h]) break
            body = body line "\n"
        }
        if (hd_interp && interpreter_hit(body) != "") INLINE_HIT = 1
        if (hd_shell) enqueue(body)
        else if (!HDQ[h]) heredoc_substitutions(body)
    }
    nheredoc = 0; hd_shell = 0; hd_interp = 0
    return i
}
function tokenize(s,    i, n, c, c2, j, dash, delim, qualifier_syntax, qualifier_groups, glob_ends) {
    delete CWD; ncd = QUEUE_COUNT[qi]
    for (i = 1; i <= ncd; i++) CWD[i] = QUEUE_DIR[qi, i]
    for (i = 1; i <= ncd; i++) add_link_possible(CWD[i])
    for (i = 1; i <= QUEUE_LINKS[qi]; i++) add_link_possible(QUEUE_LINK[qi, i])
    effective_dir = CWD[1]; cwd_depth = 0; cwd_conditional = 0; nwrap = 0
    clear_pipeline(); pipe_input = 0; filter_compound = 0
    n = length(s); i = 1; nw = 0; word = ""; wmask = ""; inword = 0; wquoted = 0; wplain = 0; wunquoted = 0; wtranslated = 0; nheredoc = 0; hd_shell = 0; hd_interp = 0; quote_boundary = 0
    qualifier_syntax = s ~ /[\047"\\$`]/
    delete W; delete WP; delete WM
    while (i <= n) {
        c = substr(s, i, 1)
        if (c == "\\") {
            c2 = substr(s, i + 1, 1)
            if (c2 == "\n") { i += 2; continue }
            wquoted = 1; addw(c2, "l"); inword = 1; i += 2; continue
        }
        if (c == "\047") {
            wquoted = 1; inword = 1; quote_boundary = 1
            j = index(substr(s, i + 1), "\047")
            if (j == 0) { addw(substr(s, i + 1), "l"); filter_compound = 1; i = n + 1; continue }
            addw(substr(s, i + 1, j - 1), "l"); quote_boundary = 1; i += j + 1; continue
        }
        if (c == "$" && substr(s, i + 1, 1) == "\047") { wquoted = 1; inword = 1; quote_boundary = 1; i = ansi_c(s, i + 2, n); quote_boundary = 1; continue }
        if (c == "$" && substr(s, i + 1, 1) == "\"") { wtranslated = 1; i++; c = "\"" }
        if (c == "\"") {
            wquoted = 1; inword = 1; quote_boundary = 1; i++; dq_closed = 0
            while (i <= n) {
                c = substr(s, i, 1)
                if (c == "\\") {
                    c2 = substr(s, i + 1, 1)
                    if (c2 != "\n") addw(c2, "l")
                    i += 2; continue
                }
                if (c == "\"") { quote_boundary = 1; dq_closed = 1; i++; break }
                if (c == "$" && substr(s, i + 1, 1) == "(") { i = cmdsub(s, i + 2, n); addw("x", "c"); continue }
                if (c == "`") {
                    complex = 1
                    j = index(substr(s, i + 1), "`")
                    if (j == 0) { i = n + 1; break }
                    enqueue(substr(s, i + 1, j - 1)); i += j + 1; addw("x", "c"); continue
                }
                addw(c, "d"); i++
            }
            if (!dq_closed) filter_compound = 1
            continue
        }
        if (c == "$" && substr(s, i + 1, 1) == "(") { wquoted = 1; inword = 1; wunquoted = 1; i = cmdsub(s, i + 2, n); addw("x", "c"); continue }
        if (c == "`") {
            complex = 1
            wquoted = 1; inword = 1; wunquoted = 1
            j = index(substr(s, i + 1), "`")
            if (j == 0) { i = n + 1; continue }
            enqueue(substr(s, i + 1, j - 1)); i += j + 1; addw("x", "c"); continue
        }
        if (c == "#" && !inword) {
            j = index(substr(s, i), "\n")
            if (j == 0) { i = n + 1 } else { i += j - 1 }
            continue
        }
        if (c == " " || c == "\t" || c == "\r") { flush_word(); i++; continue }
        if (c == "\n") {
            filter_compound = 1
            end_cmd(); clear_pipeline(); pipe_input = 0; cwd_conditional = 0; i++
            if (nheredoc > 0) i = read_heredocs(s, i, n)
            continue
        }
        # `>&`, `>|` and `&>` are parts of a redirection operator, not command separators.
        if ((c == "&" || c == "|") && inword && !wquoted && word ~ />$/) { addw(c, "u"); wplain++; i++; continue }
        if (c == "&" && substr(s, i + 1, 1) == ">") { flush_word(); addw(c, "u"); inword = 1; wplain = 1; i++; continue }
        if ((c == "<" || c == ">") && substr(s, i + 1, 1) == "(") {
            complex = filter_compound = 1
            j = process_sub_end(s, i + 2)
            if (!j || inword || !nw || queued >= 64 || substr(s, j + 1, 1) ~ /[^ \t\r\n;&|()<>]/) {
                report("a process substitution whose operands cannot be checked", "run the nested command and the read separately")
                return
            }
            enqueue(substr(s, i + 2, j - i - 2))
            # The substitution supplies one descriptor operand, not a shell command separator.
            addw("/dev/fd/0", "l"); wquoted = inword = 1; i = j + 1; continue
        }
        if (c == "(") {
            j = glob_end(s, i, glob_ends)
            if (qualifier_syntax && (inword || nw > 0 || substr(s, i + 1, 2) == "#q") &&
                (!j || substr(s, i, j - i + 1) ~ /[\\$`]/)) {
                if (!(i in qualifier_groups)) scan_zsh_qualifier_groups(s, i, n, qualifier_groups)
                if (qualifier_groups[i]) report_zsh_code_qualifier()
            }
            if (j && (inword || nw > 0 || substr(s, j + 1, 1) ~ /^[A-Za-z0-9_.]$/)) {
                inword = 1; addw(substr(s, i, j - i + 1), "u"); i = j + 1; continue
            }
        }
        if (c == ";" || c == "&" || c == "|" || c == "(" || c == ")") {
            filter_compound = 1
            end_cmd()
            c2 = substr(s, i + 1, 1)
            if (c == "(") push_cwd_scope()
            else if (c == ")") pop_cwd_scope()
            else if (c == "|" && c2 != "|") {
                pipe_input = 1
                if (c2 == "&") i++
            } else {
                clear_pipeline(); pipe_input = 0
                cwd_conditional = (c ~ /[&|]/ && c2 == c)
                if (cwd_conditional) i++
            }
            complex = 1
            i++; continue
        }
        if (substr(s, i, 2) == "<<" && substr(s, i, 3) != "<<<") {
            complex = 1
            flush_word(); i += 2; dash = 0
            if (substr(s, i, 1) == "-") { dash = 1; i++ }
            while (substr(s, i, 1) == " " || substr(s, i, 1) == "\t") i++
            delim = ""; delim_quoted = 0
            while (i <= n) {
                c = substr(s, i, 1)
                if (c ~ /[ \t\n;&|()<>]/) break
                if (c != "\047" && c != "\"" && c != "\\") delim = delim c
                else delim_quoted = 1
                i++
            }
            nheredoc++; HD[nheredoc] = delim; HDDASH[nheredoc] = dash; HDQ[nheredoc] = delim_quoted
            continue
        }
        if (c == "<") {
            complex = 1
            if (word !~ /^[0-9]+$/ || wquoted) flush_word()
            addw(c, "u"); inword = 1; wplain++; i++
            while (i <= n && substr(s, i, 1) ~ /[<>&]/) { addw(substr(s, i, 1), "u"); wplain++; i++ }
            flush_word(); continue
        }
        if (c == ">") complex = 1
        if (!wquoted) wplain++
        addw(c, "u"); inword = 1; i++
    }
    end_cmd()
}

# ── option parsing shared by the CLIs: positionals P/PI, output format, -f/--format value, --raw ──
function gh_short_options(A, i, shortvals, output_filters,    j, f, rest, value) {
    for (j = 2; j <= length(A[i]); j++) {
        f = substr(A[i], j, 1)
        if (!index(shortvals, f)) continue
        rest = substr(A[i], j + 1)
        if (rest == "") value = A[++i]
        else { value = rest; sub(/^=/, "", value) }
        if (f == "q" || (f == "t" && output_filters == 1)) check_gh_filter(value)
        return i
    }
    return i
}
function kparse(A, s, n, shortvals, output_filters,    i, w, eq, key, val, f, rest) {
    delete P; delete PI
    np = 0; outfmt = ""; fmtval = ""; tmpl = ""; tmplfile = 0; dd = 0; raw = 0
    for (i = s; i <= n; i++) {
        w = A[i]
        if (w == "--") { dd = i; break }
        if (substr(w, 1, 2) == "--") {
            eq = index(w, "="); key = w; val = ""
            if (eq) { key = substr(w, 1, eq - 1); val = substr(w, eq + 1) }
            if (output_filters && (key == "--jq" || key == "--template")) {
                if (!eq) { i++; val = A[i] }
                check_gh_filter(val)
            }
            else if (key == "--output") { if (!eq) { i++; val = A[i] } outfmt = tolower(val) }
            else if (key == "--format") { if (!eq) { i++; val = A[i] } fmtval = val }
            else if (key == "--template") {
                if (!eq) { i++; val = A[i] } tmpl = val
                if (val ~ /^[[:space:]]*@/ || val !~ /[{]/) tmplfile = 1
            }
            else if (key == "--template-file") { if (!eq) i++; tmplfile = 1 }
            else if (key == "--raw") raw = 1
            else if (!eq && (key in LV)) i++
            continue
        }
        if (substr(w, 1, 1) == "-" && length(w) > 1) {
            if (output_filters) { i = gh_short_options(A, i, shortvals, output_filters); continue }
            f = substr(w, 2, 1); rest = substr(w, 3)
            if (f == "o") {
                if (rest == "") { i++; val = A[i] } else val = (substr(rest, 1, 1) == "=" ? substr(rest, 2) : rest)
                outfmt = tolower(val)
            } else if (f == "f" && index(shortvals, "f")) {
                if (rest == "") { i++; val = A[i] } else val = (substr(rest, 1, 1) == "=" ? substr(rest, 2) : rest)
                fmtval = val
            } else if (rest == "" && f != "" && index(shortvals, f)) i++
            continue
        }
        np++; P[np] = w; PI[np] = i
    }
}
# Projection paths pass only through these explicit field shapes.
function proj_path_allowed(t, inrange) {
    if (!inrange) sub(/^\.items\[(\*|[0-9]+)\]/, "", t)
    if (t ~ /^\.(kind|apiversion)$/) return 1
    if (t ~ /^\.metadata\.(name|namespace|uid|creationtimestamp|resourceversion|generation|deletiontimestamp)$/) return 1
    if (t ~ /^\.metadata\.labels(\.[a-z0-9_-]+)?$/) return 1
    if (t ~ /^\.metadata\.ownerreferences\[(\*|[0-9]+)\]\.(name|kind|uid)$/) return 1
    if (t ~ /^\.status(\.[a-z0-9_-]+|\[(\*|[0-9]+)\])*$/) return 1
    if (t ~ /^\.spec(\.template\.spec)?\.(containers|initcontainers|ephemeralcontainers)\[(\*|[0-9]+)\]\.(name|image|imagepullpolicy)$/) return 1
    return t ~ /^\.spec\.(nodename|replicas|serviceaccountname|schedulername|restartpolicy|type|clusterip)$/
}
function proj_columns_allowed(t,    columns, n, k, p, colon) {
    n = split(tolower(t), columns, ","); if (!n) return 0
    for (k = 1; k <= n; k++) {
        p = columns[k]; gsub(/[[:space:]]/, "", p)
        colon = index(p, ":"); if (colon <= 1) return 0
        p = substr(p, colon + 1)
        if (p !~ /^\./) p = "." p
        if (!proj_path_allowed(p, 0)) return 0
    }
    return 1
}
function proj_jsonpath_allowed(t,    i, c, segment, active, quote, escaped, literal, depth) {
    t = tolower(t)
    for (i = 1; i <= length(t); i++) {
        c = substr(t, i, 1)
        if (!active) {
            if (c == "}") return 0
            if (c == "{") { active = 1; segment = ""; literal = 0 }
            continue
        }
        if (c == "{") return 0
        if (c == "}") {
            if (quote != "") return 0
            if (!literal) {
                if (segment == "range.items[*]") depth++
                else if (segment == "end") { if (!depth) return 0; depth-- }
                else if (!proj_path_allowed(segment, depth > 0)) return 0
            }
            active = 0; continue
        }
        if (quote != "") {
            if (escaped) escaped = 0
            else if (c == "\\") escaped = 1
            else if (c == quote) { quote = ""; literal = 1 }
        } else if (c !~ /[[:space:]]/) {
            if (literal) return 0
            if (c == "\"" || c == SQ) {
                if (segment != "") return 0
                quote = c
            } else segment = segment c
        }
    }
    return !active && !depth
}
function skipopts(A, s, n, vals) {
    while (s <= n && substr(A[s], 1, 1) == "-") {
        if (length(A[s]) == 2 && index(vals, substr(A[s], 2, 1))) s += 2
        else s++
    }
    return s
}
function is_assign(w) { return w ~ /^[A-Za-z_][A-Za-z0-9_]*(\[[^]]*\])?\+?=/ }

# ── file classification for the reader commands ──
function code_name_pattern() { return "[.](cs|fs|vb|ts|tsx|js|jsx|mjs|cjs|go|py|java|kt|kts|ex|exs|rb|rs|swift|md|mdx)$" }
function code_file(b) { return b ~ code_name_pattern() }
# Build and markup files cannot hold values, so a dotted Env segment in their names (Cratis.Env.Tool.csproj) is not an env copy.
function build_file(b) { return b ~ /\.(csproj|fsproj|vbproj|sln|slnx|props|targets|css|scss|less|html|htm|razor|cshtml|resx|xaml)$/ }
# A design-token file is not a credential: a stylesheet, or a file under a design, theme or style directory, is
# fine unless it sits in a secrets or credentials directory. A bare token.json (an OAuth refresh-token file) is not.
function token_ok(l, b) {
    if (l ~ /(^|\/)(secrets?|credentials?)\//) return 0
    if (b ~ /\.(css|scss|less)$/) return 1
    return l ~ /(^|\/)(design|design-tokens|themes?|styles?)\//
}
function absolute_path(w, dir,    parts, count, k, path, depth, segments) {
    if (dir == "") dir = effective_dir != "" ? effective_dir : ENVIRON["GS_CWD_FALLBACK"]
    if (w !~ /^\//) w = dir "/" w
    count = split(w, parts, "/")
    for (k = 1; k <= count; k++) {
        if (parts[k] == "" || parts[k] == ".") continue
        if (parts[k] == "..") { if (depth > 0) depth--; continue }
        segments[++depth] = parts[k]
    }
    for (k = 1; k <= depth; k++) path = path "/" segments[k]
    while (sub(/^\/proc\/(self|thread-self|[0-9]+)\/root(\/|$)/, "/", path)) {}
    return path == "" ? "/" : path
}
# All recursive roots use this matcher, including defaults and directory changes. Expansion is symbolic:
# shell text is never evaluated, and patterns are intersected only with the finite mount ancestor chain.
function mount_ancestor(w, m, dir,    path, mount, parent, k, paths, count, home, literal) {
    if (w ~ /[$`]/ || m ~ /[cC]/ || dir ~ /[$`]/) return 0
    if (dir == "\001") return 1
    if (w ~ /^~/) {
        if (w !~ /^~(\/|$)/ || ENVIRON["HOME"] == "") return 1
        home = ENVIRON["HOME"]; literal = home; gsub(/./, "l", literal)
        w = home substr(w, 2); m = literal substr(m, 2)
    }
    resolve(w, m)
    count = nalt
    for (k = 1; k <= count; k++) paths[k] = ALT[k]
    for (k = 1; k <= count; k++) {
        if (paths[k] ~ /[\001\003]/ && w != "\001") continue
        if (w == "\001") return 1
        path = absolute_path(paths[k], dir)
        for (mount in SECRET_MOUNT) {
            parent = mount
            while (parent != "") {
                if (pattern_match(path, parent)) return 1
                sub(/\/[^\/]*$/, "", parent)
            }
            if (pattern_match(path, "/")) return 1
        }
    }
    return 0
}
function token_name_pattern() { return "(^|[._-])tokens?($|[._-])" }
function token_name(b) { return b ~ token_name_pattern() }
function credential_store_path(path) {
    return path ~ /(^|\/)(\.config\/(gh\/hosts\.yml|hub|gcloud\/credentials\.db|op\/config)|\.microsoft\/usersecrets\/[^\/]+\/secrets\.json|\.nuget\/nuget\/nuget\.config|\.m2\/settings\.xml)$/
}
# These names describe source, package archives, or shipped plan metadata, not token values.
# Apply this only to the ambiguous token-name rule in the directory scan, not to other credential rules.
function scanned_token_metadata(l, b) {
    return b ~ /\.(sh|[cm]ts|[cm]?[jt]s\.map)$/ ||
        (l ~ /(^|\/)\.yarn\/cache\// && b ~ /\.(zip|tgz)$/) ||
        (l ~ /\/node_modules\// && b ~ /(^|[._-])token-plan(-[a-z]+)?\.json$/)
}
function sensitive_path(w, non_token_file, scanned,    l, b, mount, normalized, k) {
    l = tolower(w); b = l; sub(/.*\//, "", b)
    if (l ~ /(^|\/)\.kube\// || b == "kubeconfig" || b ~ /\.kubeconfig$/) return "a kubeconfig"
    # Every name starting with .env stays protected (.env2, .envprod, .envrc.local, .env-prod); only the
    # dictionary words .environment, .environments and .envs, as a whole stem, are ordinary file names.
    if ((b ~ /^\.env/ && b !~ /^\.(environments?|envs)([.]|$)/) || b ~ /\.env$/) { if (b ~ /\.(example|sample|template|dist|defaults?)$/) return ""; return "an .env file" }
    # A named copy or variant (app.env.old, prod.env.local, app.env~) is protected like the file itself; templates and source files are not.
    if (b ~ /.\.env[.~]/ && b !~ /\.(example|sample|template|dist|defaults?)$/ && !code_file(b) && !build_file(b)) return "an .env file"
    # Unambiguous credential extensions also protect disguised source suffixes; ambiguous words
    # such as Signing.Key.cs are source unless the credential extension is final.
    if (b ~ /\.(pem|p12|pfx)([.]|$)/ || b ~ /\.(key|jks|keystore|kdbx)[.]*$/) return "a key or certificate file"
    if (b == "id_rsa" || b == "id_ed25519" || b == "id_ecdsa" || b == "id_dsa") return "a private key"
    if (!non_token_file && token_name(b) && !code_file(b) && !token_ok(l, b) && !(scanned && scanned_token_metadata(l, b))) return "a token file"
    if (b == ".netrc" || b == ".npmrc" || b == ".pgpass" || b == ".pypirc" || b == ".git-credentials") return "a credentials file"
    if (b == "credentials" || b ~ /credential.*\.json([.]|$)/ ||
        b ~ /credentials.*\.(yaml|yml|xml|ini|toml|txt|conf|properties|config)([.]|$)/ ||
        b ~ /secrets\.ya?ml([.]|$)/) return "a credentials file"
    if (credential_store_path(l)) return "a credentials file"
    if (l ~ /\.docker\/config\.json$/) return "the Docker registry credentials"
    if (l ~ /(^|\/)(\.ssh|\.aws)\/?$/) return "a credential directory"
    if (l ~ /\/proc\/[^\/]*\/environ$/ || l ~ /\/proc\/(self|[0-9]+)\/task\/([0-9]+|[*\004])\/environ$/) return "a process environment"
    if (scanned) {
        for (mount in SECRET_MOUNT) if (index(l, mount "/") == 1) return "mounted secrets"
        return ""
    }
    for (k = 1; k <= ncd; k++) {
        normalized = tolower(absolute_path(w, cwd_at(k)))
        if (credential_store_path(normalized)) return "a credentials file"
        for (mount in SECRET_MOUNT) if (l == mount || index(l, mount "/") == 1 || normalized == mount || index(normalized, mount "/") == 1) return "mounted secrets"
    }
    return ""
}

# ── word resolution: what the shell reads a word as ──
# resolve() fills ALT[1..nalt]. \001 is an unresolved expansion; \003 is an external runtime value.
# \004 and \005 are pathname glob stars and single-character patterns, subject to default shell dot rules.
# Bindings anywhere in the command contribute alternatives. An incomplete expansion or a reached cap is never
# discarded: it becomes unresolved and is checked against protected names before a read is allowed.
function mask_of(A, k,    m) { m = VM[k]; return (length(m) == length(A[k])) ? m : "" }
function expands(w, m,    k, c, mk) {
    if (m == "") return 0
    for (k = length(w); k > 0; k--) {
        c = substr(w, k, 1); mk = tolower(substr(m, k, 1))
        if (mk == "c" || (c == "$" && mk != "l") || (mk == "u" && (c ~ /[*?[{()]/ || glob_negation(w, k)))) return 1
    }
    return 0
}
function find_group(    i, j, depth, c) {
    for (i = 1; i <= length(gw); i++) {
        if (tolower(substr(gm, i, 1)) != "u" || substr(gw, i, 1) != "{" || (i > 1 && substr(gw, i - 1, 1) == "$")) continue
        depth = 0; gnc = 0
        for (j = i; j <= length(gw); j++) {
            if (tolower(substr(gm, j, 1)) != "u") continue
            c = substr(gw, j, 1)
            if (c == "{") depth++
            else if (c == "}") { depth--; if (depth == 0) break }
            else if (c == "," && depth == 1) GCP[++gnc] = j
        }
        if (j > length(gw)) continue
        gs = i; ge = j
        if (gnc > 0) return 1
        if (index(substr(gw, i, j - i), "..")) return 2
    }
    return 0
}
function brace_all(w, m,    head, tail, r, k, e, a, pre, prem, suf, sufm) {
    nf = 0; delete FW; delete FM; delete QW; delete QM
    head = 1; tail = 1; QW[1] = w; QM[1] = m
    while (head <= tail) {
        gw = QW[head]; gm = QM[head]; head++
        r = find_group()
        if (r == 0) { FW[++nf] = gw; FM[nf] = gm; continue }
        pre = substr(gw, 1, gs - 1); prem = substr(gm, 1, gs - 1)
        suf = substr(gw, ge + 1); sufm = substr(gm, ge + 1)
        if (r == 2 || (tail - head + 1) + nf + gnc + 1 > 64) { overflow = 1; return }
        a = gs + 1
        for (k = 1; k <= gnc + 1; k++) {
            e = (k <= gnc) ? GCP[k] : ge
            tail++; QW[tail] = pre substr(gw, a, e - a) suf; QM[tail] = prem substr(gm, a, e - a) sufm; a = e + 1
        }
    }
}
# Parses the parameter expansion that starts at w[i] and fills PC[1..npc] with what it can be; returns the index of
# its last character. ${NAME:-w} ${NAME-w} ${NAME:=w} ${NAME=w} add w, ${NAME:+w} ${NAME+w} give w or nothing.
function variable_values(name,    k, j, count, result, values, masks, value_parts) {
    if (UNK[name] || ACTIVE[name] || value_depth >= 4) return "\001"
    ACTIVE[name] = 1; value_depth++
    result = "\003"; count = BVN[name]
    # One unconditional leading literal assignment, followed by a single command, has no ambient alternative.
    if (count == 1 && qi == 1 && CMD ~ ("^" name "=[A-Za-z0-9_./-]+;[ \t]*[A-Za-z][^;&|{}()<>`\n]*$")) result = ""
    delete values; delete masks
    for (k = 1; k <= count; k++) { values[k] = BV[name, k]; masks[k] = BVM[name, k] }
    for (k = 1; k <= count; k++) {
        resolve(values[k], masks[k])
        for (j = 1; j <= nalt; j++) result = result (result == "" ? "" : "\034") ALT[j]
        delete value_parts
        if (split(result, value_parts, "\034") > 64) { result = "\001"; break }
    }
    value_depth--; delete ACTIVE[name]
    return result
}
function param(w, m, i,    c, j, name, inner, op, base_value, rest, depth, bad, special, kind) {
    delete PC; npc = 1; PC[1] = "$"
    c = substr(w, i + 1, 1); name = ""; op = ""; rest = ""
    if (c == "{") {
        depth = 1
        for (j = i + 2; j <= length(w); j++) {
            c = substr(w, j, 1)
            if (c == "{") depth++
            else if (c == "}" && --depth == 0) break
        }
        if (depth != 0) { PC[1] = "\001"; return length(w) }
        inner = substr(w, i + 2, j - i - 2); i = j
        if (match(inner, /^[A-Za-z_][A-Za-z0-9_]*/)) {
            name = substr(inner, 1, RLENGTH); rest = substr(inner, RLENGTH + 1)
            if (rest != "") {
                if (match(rest, /^:?[-=+]/)) { op = substr(rest, RLENGTH, 1); rest = substr(rest, RLENGTH + 1) } else bad = 1
            }
        } else if (inner ~ /^([0-9]+|[@*])$/) special = "\001"
        else if (inner ~ /^[?$!#-]$/) special = "\003"
        else bad = 1
        if (rest ~ /[$`{}]/) bad = 1
    } else if (c ~ /^[A-Za-z_]$/) {
        kind = tolower(substr(m, i, 1))
        for (j = i + 1; j <= length(w) && substr(w, j, 1) ~ /^[A-Za-z0-9_]$/ && substr(m, j, 1) == kind; j++) name = name substr(w, j, 1)
        i = j - 1
    } else if (c ~ /^[0-9@*#?$!-]$/) { special = (c ~ /^[1-9@*]$/) ? "\001" : "\003"; i++ }
    else return i
    if (name == "_") special = "\001"
    if (bad) { PC[1] = "\001"; return i }
    if (op == "=") bind_value(name, rest, "")
    base_value = (special != "") ? special : variable_values(name)
    delete PC; npc = split(base_value, PC, "\034")
    if (op == "+") { npc = 2; PC[1] = rest; PC[2] = "" }
    else if (op == "-" || op == "=") PC[++npc] = rest
    return i
}
function cross(    k, j, t) {
    t = 0
    if (ncur * npc > 64) { overflow = 1; return }
    for (k = 1; k <= ncur; k++) for (j = 1; j <= npc; j++) NXT[++t] = CUR[k] PC[j]
    delete CUR
    for (k = 1; k <= t; k++) CUR[k] = NXT[k]
    ncur = t; delete NXT
}
function bracket_end(w, i,    j, marker, end) {
    j = i + 1
    if (substr(w, j, 1) ~ /[!^]/) j++
    if (substr(w, j, 1) == "]") j++
    for (; j <= length(w); j++) {
        if (substr(w, j, 1) == "]") return j
        marker = substr(w, j + 1, 1)
        if (substr(w, j, 1) == "[" && marker ~ /[:.=]/) {
            end = index(substr(w, j + 2), marker "]")
            if (!end) return 0
            j += end + 2
        }
    }
    return 0
}
function expand_item(w, m,    i, n, c, mk, lit, j, saved, count) {
    n = length(w); ncur = 1; delete CUR; CUR[1] = ""; lit = ""
    for (i = 1; i <= n; i++) {
        c = substr(w, i, 1); mk = tolower(substr(m, i, 1))
        if (mk == "c") lit = lit "\003"
        else if (c == "$" && mk != "l") {
            delete PC; npc = 1; PC[1] = lit; cross(); lit = ""
            delete saved; count = ncur
            for (j = 1; j <= count; j++) saved[j] = CUR[j]
            i = param(w, m, i)
            delete CUR; ncur = count
            for (j = 1; j <= count; j++) CUR[j] = saved[j]
            if (mk == "u") for (j = 1; j <= npc; j++) if (PC[j] ~ /[*?[ \t\n]/) PC[j] = "\001"
            cross()
        }
        else if (mk == "u" && (c == "*" || glob_negation(w, i))) lit = lit "\004"
        else if (mk == "u" && c == "?") lit = lit "\005"
        else if (mk == "u" && c == "[" && (j = bracket_end(w, i)) > 0) { lit = lit "\006" substr(w, i + 1, j - i - 1) "\007"; i = j }
        else if (mk == "u" && c == "{") lit = lit "\001"
        else lit = lit c
    }
    delete PC; npc = 1; PC[1] = lit; cross()
}
function resolve(w, m,    k, j, words, masks, count, resolved_values, nr, failed) {
    overflow = 0; brace_all(w, m)
    delete words; delete masks; delete resolved_values
    count = nf; failed = overflow
    for (k = 1; k <= count; k++) { words[k] = FW[k]; masks[k] = FM[k] }
    for (k = 1; k <= count && !failed; k++) {
        expand_item(words[k], masks[k])
        if (overflow || nr + ncur > 64) failed = 1
        else for (j = 1; j <= ncur; j++) resolved_values[++nr] = CUR[j]
    }
    delete ALT; nalt = nr
    for (j = 1; j <= nr; j++) ALT[j] = resolved_values[j]
    if (failed) { delete ALT; nalt = 1; ALT[1] = "\001" }
}
function has_sentinel(b) { return b ~ /[\001-\007]/ }
function only_runtime(b,    t) { t = b; gsub("\003", "", t); return t == "" }
# A shell bracket with escapes or nonportable class syntax is widened, never narrowed.
# In particular a trailing backslash must not escape the closing bracket in an awk regex.
function bracket_rx(body,    check, k, before, after) {
    if (body == "" || index(body, "\\")) return "[^/]"
    if (index(body, "[:") && index(body, "-")) return "[^/]"
    sub(/^!/, "^", body); check = body
    # Preserve portable POSIX classes, but never feed unknown classes/collation to awk.
    gsub(/\[:(alnum|alpha|blank|cntrl|digit|graph|lower|print|punct|space|upper|xdigit):\]/, "x", check)
    sub(/^\^/, "", check)
    if (check == "" || check ~ /[\[\]^]/) return "[^/]"
    for (k = 2; k < length(check); k++) if (substr(check, k, 1) == "-") {
        before = substr(check, k - 1, 1); after = substr(check, k + 1, 1)
        if (before == "-" || after == "-" || before > after) return "[^/]"
    }
    return "[" body "]"
}
# An anchored regex for a name that can hold sentinels: \001 and \003 match any string, \002 one character.
function rxize(b,    k, c, r, j, bracket) {
    r = ""
    for (k = 1; k <= length(b); k++) {
        c = substr(b, k, 1)
        if (c == "\001" || c == "\003") r = r ".*"
        else if (c == "\004") r = r "[^/]*"
        else if (c == "\002" || c == "\005") r = r "[^/]"
        else if (c == "\006") {
            j = index(substr(b, k + 1), "\007"); bracket = substr(b, k + 1, j - 1)
            r = r bracket_rx(bracket); k += j
        }
        else if (index(".[]()*+?{}|^$\\", c)) r = r "\\" c
        else r = r c
    }
    return "^" r "$"
}
# Globs use case-sensitive, per-segment matching with Bash default leading-dot rules. Runtime expansions
# are different: they can supply a leading dot without pathname expansion.
function pattern_match(pattern, candidate,    pattern_parts, candidate_parts, np, nc, k) {
    delete pattern_parts; delete candidate_parts
    np = split(pattern, pattern_parts, "/"); nc = split(candidate, candidate_parts, "/")
    if (np != nc) return 0
    for (k = 1; k <= np; k++) {
        if (substr(candidate_parts[k], 1, 1) == "." && substr(pattern_parts[k], 1, 1) ~ /[\004-\006]/) return 0
        if (candidate_parts[k] !~ rxize(pattern_parts[k])) return 0
    }
    return 1
}
# Intersection of two wildcard segments, used for the complete protected extension suffixes rather than
# a handful of sample key names. States advance monotonically, including empty star transitions.
function pattern_units(a, U,    k, n, j) {
    delete U
    for (k = 1; k <= length(a); k++) {
        if (substr(a, k, 1) == "\006") {
            j = index(substr(a, k + 1), "\007"); U[++n] = substr(a, k, j + 1); k += j
        } else U[++n] = substr(a, k, 1)
    }
    return n
}
function non_dot_character(unit,    k, rx) {
    if (substr(unit, 1, 1) != "\006") return unit != "."
    if (unit ~ /[^\001-\177]/) return 1
    rx = rxize(unit)
    for (k = 1; k < 128; k++) if (k != 46 && k != 47 && CH[k] ~ rx) return 1
    return 0
}
function overlap(a, b,    states, i, j, z, x, y, ax, by, na, nb, au, bu, hidden) {
    delete states
    na = pattern_units(a, au); nb = pattern_units(b, bu); states[0,0,0] = 1
    hidden = (substr(a, 1, 1) ~ /[\004-\006]/)
    for (i = 0; i <= na; i++) for (j = 0; j <= nb; j++) for (z = 0; z <= 1; z++) {
        if (!states[i,j,z]) continue
        x = au[i + 1]; y = bu[j + 1]
        ax = (x ~ /^[\001\003\004]$/); by = (y == "\004")
        if (ax) states[i+1,j,z] = 1
        if (by) states[i,j+1,z] = 1
        if (i == na || j == nb) continue
        if (ax && by) states[i,j,1] = 1
        else if (ax) {
            if (!hidden || z || y != ".") states[i,j+1,1] = 1
        } else if (by) {
            if (!hidden || z || non_dot_character(x)) states[i+1,j,1] = 1
        } else if ((!hidden || z || y != ".") && y ~ rxize(x)) states[i+1,j+1,1] = 1
    }
    return states[na,nb,1]
}
function path_probe(a, probe,    path_parts, probe_parts, n, m, k, tail) {
    delete path_parts; delete probe_parts
    n = split(a, path_parts, "/"); m = split(probe, probe_parts, "/")
    if (n < m) return 0
    tail = path_parts[n-m+1]
    for (k = n-m+2; k <= n; k++) tail = tail "/" path_parts[k]
    return pattern_match(tail, probe)
}
# Resolve only one star between literal path fragments against the filesystem.
# The fixed probe receives those fragments as quoted positional arguments: no input is evaluated as code.
# Accept only filters that consume stdin. A grep pattern after -e is never a filename or switch.
# A bare pattern must be a plain literal or one nonempty quoted fragment that cannot be a switch.
function stdin_filter(clause) {
    return clause ~ /^(head|tail)([ \t]+(-[0-9]+|-[nc][ \t]+[0-9]+))?$/ ||
        clause ~ /^grep([ \t]+-[EFGivwxcnoq]+)*[ \t]+(-e[ \t]+[^ \t]+|[.\/A-Za-z0-9_][.\/A-Za-z0-9_-]*|\035)$/
}
# Only a filename inventory can precede a pipeline here: no actions, dereference flags,
# unquoted glob roots or expression operands that could be interpreted as other predicates.
function inventory_clause(clause,    words, n, i, w) {
    n = split(clause, words, /[ \t]+/)
    if (words[1] != "find" || n < 2 || words[2] !~ /^[.\/A-Za-z0-9_][.\/A-Za-z0-9_-]*$/) return 0
    for (i = 3; i <= n; i++) {
        w = words[i]
        if (w ~ /^(-print|-prune|-o)$/) continue
        if (w == "-type" && ++i <= n && words[i] ~ /^[df]$/) continue
        if (w ~ /^-(name|path)$/ && ++i <= n && words[i] ~ /^([.\/A-Za-z0-9_][.\/A-Za-z0-9_-]*|[\035\036])$/) continue
        return 0
    }
    return 1
}
# Additional readers must not invoke helpers or accept a glob in an option position.
function companion_reader(clause,    path) {
    path = "([./A-Za-z0-9_][./A-Za-z0-9_-]*|\035)"
    return clause ~ ("^cat([ \t]+" path ")+$") ||
        clause ~ ("^grep([ \t]+-[EFGivwxcnoqhrRlLHsI]+)*[ \t]+" path "([ \t]+-r)?([ \t]+" path ")+$")
}
# Recognize && or ; chains with readers, plain ls listings, literal read-only Git metadata,
# and stdin-only filters after a reader. Expansions and other shell syntax fail closed.
# The semantic command index binds each probe to the reader that supplied the glob.
function probe_read_chain(text, prior,    i, c, q, normal, n, k, reader_found, pipe_reader, clause, parts, separators, last_separator, semicolon, reader_after_semicolon) {
    for (i = 1; i <= length(text); i++) {
        c = substr(text, i, 1)
        if (c ~ /[\001-\010\012-\037\177]/) return 0
        if (q == "\047") { if (c == q) q = ""; continue }
        if (c ~ /[$`\\]/) return 0
        if (q == "\"") { if (c == q) q = ""; continue }
        if (c == "\047" || c == "\"") {
            q = c
            # Never confuse a quoted switch or an empty quoted fragment with a non-option pattern.
            c = substr(text, i + 1, 1); normal = normal ((c == q || c == "-") ? "\036" : "\035")
            continue
        }
        # Ignore exactly one inert redirect spelling, never an arbitrary output path or descriptor.
        if (c == "2" && i > 1 && substr(text, i - 1, 1) ~ /[ \t]/ && substr(text, i, 11) == "2>/dev/null" &&
            (i + 11 > length(text) || substr(text, i + 11, 1) ~ /[ \t;|&]/)) { i += 10; continue }
        if (c == "&" && substr(text, i + 1, 1) == "&") { normal = normal "\034"; separators[++last_separator] = "&&"; i++; continue }
        if (c == "|" || c == ";") { normal = normal "\034"; separators[++last_separator] = c; continue }
        if (c ~ /[&(){}<>]/) return 0
        normal = normal c
    }
    if (q != "") return 0
    n = split(normal, parts, "\034")
    for (k = 1; k < n; k++) if (separators[k] == ";") semicolon = 1
    for (k = 1; k <= n; k++) {
        clause = parts[k]; sub(/^[ \t]+/, "", clause); sub(/[ \t]+$/, "", clause)
        if (separators[k - 1] == ";") reader_after_semicolon = 1
        if (separators[k - 1] == "|") {
            if (!pipe_reader || !stdin_filter(clause)) return 0
            continue
        }
        pipe_reader = clause ~ /^(cat|rg|grep|egrep|fgrep|head|tail|wc)[ \t]/
        if (pipe_reader) {
            if (prior + k == commands) {
                reader_found = 1
                glob_recursive = reader_may_recurse(PROBE_WORDS, PROBE_COUNT)
                glob_check_caller = prior && reader_after_semicolon
            } else if (!companion_reader(clause)) return 0
            continue
        }
        if (inventory_clause(clause)) { pipe_reader = 1; continue }
        if (separators[k] == "|") return 0
        if (clause ~ /^ls([ \t]+-[A-Za-z]+)*$/) continue
        # Git metadata stays admitted only in an && chain; a ; chain may contain only readers and plain ls.
        if (semicolon && clause ~ /^git[ \t]/) return 0
        if (clause ~ /^git[ \t]+diff([ \t]+(--cc|--stat|--check|--no-color))*$/) continue
        if (clause ~ /^git[ \t]+log([ \t]+(-[0-9]+|--format=[^ \t]+|--oneline|--no-color))*$/) continue
        if (clause ~ /^git[ \t]+(branch[ \t]+--show-current|rev-parse[ \t]+HEAD|status[ \t]+--short)$/) continue
        return 0
    }
    return reader_found
}
# Options are decoded by tokenize, not inferred from quote-masked command text.
# Only known nonrecursive grep flags can justify skipping a directory. Unknown/value options refuse.
function reader_may_recurse(A, n,    i, j, w, b, ended, pattern) {
    b = base(A[1])
    if (b ~ /^(cat|head|tail|wc)$/) return 0
    if (b !~ /^(grep|egrep|fgrep)$/) return 1
    for (i = 2; i <= n; i++) {
        w = A[i]
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && w ~ /^-/) {
            if (w == "-e" || w == "--regexp") { if (++i > n) return 1; pattern = 1; continue }
            if (w ~ /^(-e.|--regexp=)/) { pattern = 1; continue }
            if (w ~ /^--/ || w !~ /^-[EFGPivwxcnNlLoqsaHIhVzuUSyZ0]+$/) return 1
            continue
        }
        if (!pattern) pattern = 1
    }
    return 0
}
function glob_directory(    text, head, dir, prior) {
    dir = ENVIRON["GS_CWD"]; text = CMD; glob_check_caller = 0
    if (dir == "" && recursive_search(PROBE_WORDS, 1, PROBE_COUNT)) dir = ENVIRON["GS_CWD_FALLBACK"]
    if (ENVIRON["GS_GLOB_SAFE"] != "1" || dir == "" || dir !~ /^\//) return ""
    if (text ~ /^[ \t]*cd([ \t]|&&|$)/) {
        if (!match(text, /^[ \t]*cd[ \t]+(\047[^\047\n]+\047|"[^"$`\\\n]+"|[A-Za-z0-9_.\/@+-]+)[ \t]*&&/)) return ""
        head = substr(text, 1, RLENGTH); text = substr(text, RLENGTH + 1)
        sub(/^[ \t]*cd[ \t]+/, "", head); sub(/[ \t]*&&$/, "", head)
        if (head ~ /^[\047"]/) head = substr(head, 2, length(head) - 2)
        if (head ~ /^[-~]/) return ""
        if (head !~ /^\// && ENVIRON["CDPATH"] != "") return ""
        if (head ~ /^\//) dir = head; else dir = dir "/" head
        prior = 1
    }
    if (dir ~ /(^|\/)\.\.(\/|$)/ || qi != 1 || !probe_read_chain(text, prior)) return ""
    return dir
}
function glob_secret_match(a, with_suffix,    star, suffix, prefix, parent, dir, caller, kind, k) {
    if (!with_suffix && substr(a, length(a), 1) != "\004") return "a key or certificate file"
    star = index(a, "\004"); prefix = substr(a, 1, star - 1); suffix = substr(a, star + 1)
    if (!star || (!with_suffix && prefix == "") || prefix ~ /[^A-Za-z0-9._\/@+=,:%-]/ || suffix ~ /[^A-Za-z0-9._@+=,:%-]/) return "a key or certificate file"
    parent = prefix; sub(/[^\/]*$/, "", parent)
    dir = glob_directory()
    if (glob_recursive) for (k = 2; k <= PROBE_COUNT; k++) {
        if (PROBE_WORDS[k] ~ /^--(follow|dereference-recursive)$/ ||
            (base(PROBE_WORDS[1]) == "rg" && PROBE_WORDS[k] ~ /^-[^-]*L/) ||
            (base(PROBE_WORDS[1]) ~ /^(grep|egrep|fgrep)$/ && PROBE_WORDS[k] ~ /^-[^-]*R/)) return "a key or certificate file"
    }
    if (dir == "" || parent ~ /(^|\/)\.\.(\/|$)/) return "a key or certificate file"
    kind = glob_matches_in(dir, prefix, suffix)
    if (kind != "" || !glob_check_caller || prefix ~ /^\//) return kind
    # A semicolon before the reader can reach it even if the initial cd failed.
    caller = ENVIRON["GS_CWD"]
    if (caller !~ /^\// || caller ~ /(^|\/)\.\.(\/|$)/) return "a key or certificate file"
    return caller == dir ? "" : glob_matches_in(caller, prefix, suffix)
}
function glob_matches_in(dir, prefix, suffix,    script, cmd, line, count, ok, kind, found, name, original, basename, k) {
    # Compare the actual directories reached under both cd modes before probing.
    script = "unset GLOBIGNORE CDPATH; shopt -u failglob; shopt -s nullglob dotglob nocaseglob; " \
        "checked_cd() { local logical; logical=$(cd -L -- \"$1\" && pwd -P) || return 3; " \
        "cd -P -- \"$1\" || return 3; [ \"$logical\" = \"$PWD\" ] && [ -r . ] && [ -x . ]; }; " \
        "checked_cd \"$1\" || exit 3; parent=${2%/*}; stem=${2##*/}; [ \"$parent\" != \"$2\" ] || parent=.; " \
        "probe=$parent; while [ ! -e \"$probe\" ]; do [ ! -L \"$probe\" ] || exit 3; next=${probe%/*}; " \
        "[ \"$next\" != \"$probe\" ] || next=.; probe=$next; done; " \
        "checked_cd \"$probe\" || exit 3; [ \"$probe\" = \"$parent\" ] || { echo OK; exit 0; }; " \
        "scan_file() { local f=\"$1\" depth=\"$2\" child; seen=$((seen+1)); " \
        "[ \"$seen\" -le 20000 ] && [ \"$depth\" -le 64 ] || return 3; " \
        "if [ -L \"$f\" ]; then [ \"$depth\" -gt 0 ] && return 0; return 3; fi; " \
        "case \"$PWD/$f\" in *[!a-zA-Z0-9._/@+=,:%-]*) return 3;; esac; " \
        "if [ -d \"$f\" ]; then [ -r \"$f\" ] && [ -x \"$f\" ] || return 3; " \
        "for child in \"$f\"/*; do scan_file \"$child\" $((depth+1)) || return 3; done; " \
        "else [ -f \"$f\" ] || return 3; printf \"F:%s\\n\" \"$PWD/$f\"; fi; }; " \
        "n=0; seen=0; for f in \"$stem\"*\"$4\"; do n=$((n+1)); [ \"$n\" -le 200 ] && [ ! -L \"$f\" ] || exit 3; " \
        "if [ -d \"$f\" ] && [ \"$3\" != 1 ]; then continue; fi; " \
        "scan_file \"$f\" 0 || exit 3; done; echo OK"
    cmd = "bash -c " shell_quote(script) " guard-glob " shell_quote(dir) " " shell_quote(prefix) " " shell_quote(glob_recursive ? "1" : "0") " " shell_quote(suffix) " 2>/dev/null"
    while ((cmd | getline line) > 0) {
        if (line == "OK") { ok = 1; continue }
        if (ok || substr(line, 1, 2) != "F:" || ++count > 20000) { ok = 0; break }
        name = substr(line, 3); kind = sensitive_path(name)
        basename = name; sub(/.*\//, "", basename)
        original = prefix; sub(/[^\/]*$/, "", original); original = original basename
        if (original !~ /^\//) original = dir "/" original
        if (kind == "") kind = sensitive_path(original)
        for (k = 1; k <= nextension; k++) if (tolower(name) ~ ("\\." EXT[k] "$")) kind = "a key or certificate file"
        if (kind != "" && found == "") { found = kind; matched_file = name }
    }
    if (close(cmd) != 0 || !ok) { matched_file = ""; return "a key or certificate file" }
    # Explicit credential-name prefixes stay protected even before those files exist.
    if (!count && base(prefix) != "") for (k = 1; k <= nprobe; k++) {
        if (index(PROBE[k], tolower(base(prefix))) == 1 && sensitive_path(PROBE[k]) != "") return sensitive_path(PROBE[k])
    }
    # With a fixed suffix, the directory alone is not a possible file match.
    if (!count && !filenames_only && (base(prefix) ~ /^(secrets?|cert(ificate)?s?|keys?|private|credentials?)([._-]|$)/ || tolower(prefix) ~ /\.(pem|key|p12|pfx|jks|keystore|kdbx|kubeconfig|env)([._-]|$)/ || sensitive_path(join_path(dir, prefix) suffix) != "")) return "a key or certificate file"
    return found
}
# For globs that cannot be checked against bounded real matches, intersect the basename with
# the token-name rule: a token/tokens component, optionally bounded by ., _ or -. A fixed
# source suffix is exempt just as it is for literal paths (*.cs and src/**/*.ts remain usable).
function token_glob(b,    i, j, left, right, separators) {
    b = tolower(b)
    if (code_file(b) || b ~ /\.(css|scss|less)$/) return 0
    if (length(b) > 255) return 1
    # The literal name classifier folds case. Broaden POSIX case classes before testing it.
    gsub(/\[:(upper|lower):\]/, "[:alpha:]", b)
    separators = "._-"
    for (i = 0; i <= 3; i++) for (j = 0; j <= 3; j++) {
        left = i ? "\004" substr(separators, i, 1) : ""
        right = j ? substr(separators, j, 1) "\004" : ""
        if (overlap(b, left "token" right) || overlap(b, left "tokens" right)) return 1
    }
    return 0
}
function alt_kind(a,    b, d, kind, k, glob) {
    # Runtime text can supply a pathname or switch, even with a fixed suffix. Never evaluate it.
    if (a ~ /[\001\003]/) return "an unresolved file name that may name a protected file"
    if (!has_sentinel(a)) return sensitive_path(a)
    b = without_trailing_slashes(a); sub(/.*\//, "", b)
    glob = (a ~ /[\004-\006]/)
    # Keep the bounded literal-prefix reader probe; it checks real matches rather than guesses.
    if (glob && substr(a, length(a), 1) == "\004") return glob_secret_match(a)
    if (glob && b ~ /[\004-\006]/ && token_glob(b)) {
        # A single star with a fixed suffix can be decided from bounded real matches.
        if (b ~ /\004.*\.[A-Za-z0-9_+-]+$/) {
            kind = glob_secret_match(a, 1)
            if (kind != "") return kind
        } else return "a token file"
    }
    d = a; sub(/[^\/]*$/, "", d)
    if (has_sentinel(b)) {
        for (k = 1; k <= nprobe; k++) if (pattern_match(b, PROBE[k])) {
            kind = sensitive_path(d PROBE[k])
            if (kind != "") return kind
            if (PROBE[k] == "credentials" || PROBE[k] == ".pypirc") return "a credentials file"
        }
        for (k = 1; k <= nextension; k++) if (overlap(b, "\004." EXT[k])) return glob_secret_match(a)
    } else if (glob) {
        if ((kind = sensitive_path(a)) != "") return kind
        for (k = 1; k <= nprobe; k++) if (b == PROBE[k]) {
            kind = sensitive_path(d b)
            if (kind != "") return kind
            if (b == "credentials" || b == ".pypirc") return "a credentials file"
        }
        for (k = 1; k <= nextension; k++) if (b ~ ("\\." EXT[k] "$")) return "a key or certificate file"
    }
    for (k = 1; k <= nprobe2; k++) if (path_probe(a, PROBE2[k])) return sensitive_path(PROBE2[k])
    # User Secrets uses an arbitrary project ID in the penultimate component.
    if (glob && sub(/[^\/]+\/$/, "", d) && path_probe(d "id/" b, ".microsoft/usersecrets/id/secrets.json")) return "a credentials file"
    return ""
}
# The kind of protected file operand k of A names; via_pattern says the answer came from a pattern or a variable.
function operand_kind(A, k, off, filenames, trim_slash, require_resolved,    w, m, j, kind, normalized, home) {
    w = A[k]; m = mask_of(A, k); via_pattern = 0; matched_file = ""; filenames_only = filenames
    if (off > 0) { w = substr(w, off + 1); m = substr(m, off + 1) }
    if (!expands(w, m)) {
        kind = sensitive_path(w)
        if (trim_slash && kind == "" && (normalized = without_trailing_slashes(w)) != w) kind = sensitive_path(normalized)
        return kind
    }
    if (w ~ /^~\// && substr(m, 1, 1) == "u" && ENVIRON["HOME"] ~ /^\//) {
        home = ENVIRON["HOME"]; w = home substr(w, 2); gsub(/./, "l", home); m = home substr(m, 2)
    }
    resolve(w, m); via_pattern = 1
    for (j = 1; j <= nalt; j++) {
        if (require_resolved && has_sentinel(ALT[j])) continue
        kind = alt_kind(ALT[j]); if (kind != "") return kind
    }
    return ""
}
function bind_value(name, w, m,    key) {
    key = qi SUBSEP name SUBSEP w SUBSEP m
    if (key in BINDING) return
    if (pass == 2) { report("a variable the guard cannot follow", "run the read on its own with literal paths"); return }
    BINDING[key] = 1; bindings++
    BV[name, ++BVN[name]] = w; BVM[name, BVN[name]] = m
}
function unknown_binding(name) {
    UNK[name] = 1
    bind_value(name, "\001", "")
}
function set_var(w, m,    eq, name, append) {
    eq = index(w, "="); name = substr(w, 1, eq - 1); append = sub(/\+$/, "", name); sub(/\[.*$/, "", name)
    if (append) unknown_binding(name)
    bind_value(name, substr(w, eq + 1), substr(m, eq + 1))
}
function collect_bindings(A, s, n, b,    k, w, nameref) {
    if (b == "for" || b == "select") {
        if (A[s + 2] != "in") unknown_binding(A[s + 1])
        else for (k = s + 3; k <= n; k++) bind_value(A[s + 1], A[k], mask_of(A, k))
    }
    if (b ~ /^(declare|typeset|local)$/) for (k = s + 1; k <= n; k++) if (A[k] ~ /^-[a-zA-Z]*n/) nameref = 1
    for (k = s + 1; k <= n; k++) {
        w = A[k]
        if (b == "unset" && w !~ /^-/) bind_value(w, "", "")
        if ((b ~ /^(read|mapfile|readarray)$/ || nameref) && w ~ /^[A-Za-z_][A-Za-z0-9_]*$/) unknown_binding(w)
        if ((b == "getopts" && k == s + 2) || (b == "printf" && A[k - 1] == "-v") || (b == "wait" && A[k - 1] == "-p")) unknown_binding(w)
    }
}
function protected_config(w) { return w ~ /^(GLOBIGNORE|BASHOPTS|BASH_ENV|ENV)(\+?=|$)/ }
function config_report() {
    report("a protected shell configuration change cannot be checked with default glob matching", "run without changing shell glob options")
}
function allowed_option(option) { return option ~ /^(errexit|nounset|pipefail|xtrace|verbose|noglob|errtrace|functrace)$/ }
function shell_invocation(A, s, n,    k, j, flags, c, script) {
    for (k = s + 1; k <= n; k++) {
        if (A[k] == "--" || A[k] !~ /^[-+]/) break
        if (A[k] ~ /^--/) {
            # Only startup switches that preserve the checked shell syntax are safe.
            if (A[k] !~ /^--(norc|noprofile|noediting|verbose|login|version|help)$/) config_report()
            continue
        }
        flags = substr(A[k], 2); script = index(flags, "c")
        for (j = 1; j <= length(flags); j++) {
            c = substr(flags, j, 1)
            if (c != "o" && c != "O") continue
            if (j != length(flags) || expands(A[k + 1], mask_of(A, k + 1)) || !allowed_option(A[k + 1])) config_report()
            k++; break
        }
        if (script) { INLINE = 1; enqueue(A[k + 1]); return }
    }
    if (nheredoc > 0) hd_shell = 1
}
function shell_config(A, s, n, b,    k, option, j, flags, c) {
    if (b ~ /^(setopt|unsetopt|emulate)$/) config_report()
    if (b ~ /^(export|declare|typeset|local|readonly)$/)
        for (k = s + 1; k <= n; k++) if (protected_config(A[k])) config_report()
    if (b == "set") {
        for (k = s + 1; k <= n; k++) if (expands(A[k], mask_of(A, k))) config_report()
        for (k = s + 1; k <= n; k++) {
            if (A[k] == "--" || A[k] !~ /^[-+]/) break
            flags = substr(A[k], 2)
            for (j = 1; j <= length(flags); j++) {
                c = substr(flags, j, 1)
                if (c == "o") {
                    option = (j < length(flags)) ? substr(flags, j + 1) : A[++k]
                    if (!allowed_option(option)) config_report()
                    break
                }
                if (c !~ /^[euxfvET]$/) config_report()
            }
        }
    }
    if (b != "shopt") return
    for (k = s + 1; k <= n; k++) {
        if (A[k] == "extglob" || expands(A[k], mask_of(A, k)) || A[k] ~ /^-[a-zA-Z]*[su]/) config_report()
    }
}
function check_inputs(A, s, n,    k, kind) {
    for (k = s; k < n; k++) {
        if (A[k] !~ /^[0-9]*<+[>&]?$/ || tolower(substr(mask_of(A, k), 1, 1)) != "u") continue
        kind = operand_kind(A, k + 1, 0)
        if (kind != "") report("an input redirection reads " kind, "name the file and the key you need; for an env template read the .env.example")
        k++
    }
}
function note_redirect(A, s) {
    if (A[s] ~ /^[0-9]*<$/) { REDIRECT_TOKENS[++nrt] = s + 1; ROFF[nrt] = 0 }
    else if (match(A[s], /^[0-9]*<[^<>&]/)) { REDIRECT_TOKENS[++nrt] = s; ROFF[nrt] = RLENGTH - 1 }
}
function generic_files(A, s, n, why,    k, kind) {
    for (k = s + 1; k <= n; k++) {
        if (substr(A[k], 1, 1) == "-" && length(A[k]) > 1) continue
        kind = operand_kind(A, k, 0)
        if (kind != "") report(why " reads " kind " and prints credentials", "name the file and the key you need in your report; ask the user to confirm a value instead of printing it; list the directory with ls, then name the exact files")
    }
}
# A command word the shell builds by expansion: run the normal analysis for every name it can be, and refuse the
# operands that name a protected file when it cannot be resolved to one.
function dyn_command(A, s, n,    j, na, b, d, S, unresolved, rx) {
    resolve(A[s], mask_of(A, s))
    na = nalt; for (j = 1; j <= na; j++) S[j] = ALT[j]
    unresolved = 0
    for (j = 1; j <= na; j++) {
        b = tolower(S[j]); sub(/.*\//, "", b)
        if (!has_sentinel(b)) { A[s] = S[j]; VM[s] = ""; analyze(A, s, n); continue }
        unresolved = 1
        if (only_runtime(b)) continue
        rx = rxize(b)
        for (d = 1; d <= ndispatch; d++) if (DN[d] ~ rx) { A[s] = DN[d]; VM[s] = ""; analyze(A, s, n) }
    }
    if (unresolved) generic_files(A, s, n, "a command whose name is built from a pattern or variable")
}

# ── tools ──
function kube(A, s, n,    verb, m, parts, k, r, rlist, projection) {
    kparse(A, s + 1, n, "nlcsfkLR")
    projection = index(outfmt, "=") ? substr(outfmt, index(outfmt, "=") + 1) : ""
    verb = P[1]
    if (verb == "exec") {
        if (dd) analyze(A, dd + 1, n)
        else if (np >= 3) analyze(A, PI[3], n)
        return
    }
    if (verb == "config") {
        if (P[2] == "view" && raw) report("kubectl config view --raw prints the cluster credentials", "kubectl config view (redacted), kubectl config current-context, or kubectl config get-contexts")
        return
    }
    if (verb != "get" && verb != "describe") return
    # `get pods,cm` and `get pod web` name one resource type; `get svc/web secret/db` names one per argument.
    rlist = P[2]
    if (index(P[2], "/")) for (k = 3; k <= np; k++) if (index(P[k], "/")) rlist = rlist "," P[k]
    delete parts
    m = split(tolower(rlist), parts, ",")
    for (k = 1; k <= m; k++) {
        r = parts[k]; sub(/\/.*/, "", r); sub(/\..*/, "", r)
        if (r == "secret" || r == "secrets") {
            if (verb == "describe" || outfmt != "name")
                report("kubectl " verb " secret prints secret data", "kubectl get secrets -o name to list them, or name the secret and key in your report instead of reading it")
        } else if (r in SENS) {
            if (verb == "describe")
                report("kubectl describe " r " prints the full container spec, including inline credentials", "kubectl get " r " -o jsonpath=" SQ "{.items[*].spec.containers[*].image}" SQ ", -o custom-columns=NAME:.metadata.name,STATUS:.status.phase, -o name, or kubectl get events / kubectl logs; say which field you need")
            else if (outfmt != "" && outfmt !~ /^(wide|name|jsonpath|jsonpath-as-json|custom-columns|go-template|template|templatefile|go-template-file|jsonpath-file|custom-columns-file)(=|$)/)
                report("kubectl get " r " -o " outfmt " prints the full container spec, including inline credentials", "-o jsonpath=" SQ "{.items[*].spec.containers[*].image}" SQ ", -o custom-columns=NAME:.metadata.name,STATUS:.status.phase, -o name, -o wide, or the status fields you need")
            else if (tmplfile || outfmt ~ /^(templatefile|go-template-file|jsonpath-file|custom-columns-file)(=|$)/)
                report("kubectl get " r " with a file-based projection may print the full container spec, including inline credentials", "use an inline projection of the needed fields: -o jsonpath=" SQ "{.items[*].spec.containers[*].image}" SQ ", -o custom-columns=NAME:.metadata.name,STATUS:.status.phase, -o name, -o wide, or the status fields you need")
            else if (outfmt ~ /^(go-template|template)(=|$)/ || (tmpl != "" && outfmt !~ /^(jsonpath|jsonpath-as-json)(=|$)/))
                report("kubectl get " r " with a projection that selects the container spec prints the full container spec, including inline credentials", "-o jsonpath=" SQ "{.items[*].spec.containers[*].image}" SQ ", -o custom-columns=NAME:.metadata.name,STATUS:.status.phase, -o name, -o wide, or the status fields you need")
            else if ((outfmt ~ /^(jsonpath|jsonpath-as-json)(=|$)/ && (!proj_jsonpath_allowed(projection) || !proj_jsonpath_allowed(tmpl))) || (outfmt ~ /^custom-columns(=|$)/ && !proj_columns_allowed(projection)))
                report("kubectl get " r " with a projection that selects the container spec prints the full container spec, including inline credentials", "-o jsonpath=" SQ "{.items[*].spec.containers[*].image}" SQ ", -o custom-columns=NAME:.metadata.name,STATUS:.status.phase, -o name, -o wide, or the status fields you need")
        }
    }
}
function fmt_leaks(f) {
    f = tolower(f)
    return f ~ /env|json|\.args/ || f ~ /[{][{] *\.? *[}][}]/ || f ~ /\.config *[}][}]/
}
function dock(A, s, n,    off, sub1, nxt, insp, k, listing, engine) {
    engine = base(A[s]) == "nerdctl" ? "nerdctl" : "docker"
    kparse(A, s + 1, n, engine == "nerdctl" ? "Hceuwlpfvn" : "Hceuwlpfv")
    off = (engine != "nerdctl" && P[1] == "compose") ? 1 : 0
    sub1 = P[1 + off]; nxt = P[2 + off]
    insp = (sub1 == "inspect") || ((sub1 == "container" || sub1 == "image" || engine != "nerdctl" && sub1 == "service") && nxt == "inspect")
    if (insp && (fmtval == "" || fmt_leaks(fmtval)))
        report(engine " inspect prints the container environment, including credentials", engine " inspect --format " SQ "{{.State.Status}}" SQ " (or {{.Config.Image}}, {{.NetworkSettings.IPAddress}}), " engine " ps, or " engine " logs")
    if (engine == "nerdctl") return
    if (off && sub1 == "config") {
        for (k = s + 1; k <= n; k++) if (A[k] ~ /^(--services|--volumes|--profiles|--images|--networks|--quiet|-q)$/) listing = 1
        if (!listing) report("docker compose config prints the resolved environment, including credentials", "docker compose config --services, or read the compose file and name the variables instead of printing their values")
    }
    if (sub1 == "exec" && np >= 3 + off) analyze(A, PI[3 + off], n)
}
function endpoint_path(path,    i, pair, value, decoded) {
    sub(/[?#].*$/, "", path)
    endpoint_uncertain = 0
    for (i = 1; i <= length(path); i++) {
        pair = tolower(substr(path, i + 1, 2))
        if (substr(path, i, 1) == "%" && length(pair) == 2 && pair ~ /^[0-9a-f][0-9a-f]$/) {
            value = HEX[substr(pair, 1, 1)] * 16 + HEX[substr(pair, 2, 1)]
            if (value < 32 || value == 127) { endpoint_uncertain = 1; return "" }
            decoded = decoded sprintf("%c", value); i += 2
        } else decoded = decoded substr(path, i, 1)
    }
    sub(/[?#].*$/, "", decoded); gsub(/\/\/+/, "/", decoded); sub(/\/+$/, "", decoded)
    return decoded
}
# Ignore string literals and field names, but inspect expressions inside string interpolation.
function filter_reads_environment(s,    i, c, nextc, quoted, depth, parens, token, previous, level, containers, object_key) {
    for (i = 1; i <= length(s); i++) {
        c = substr(s, i, 1); nextc = substr(s, i + 1, 1)
        if (quoted) {
            if (c == "\\") {
                if (nextc == "(") { parens[++depth] = 1; quoted = 0; previous = "" }
                i++
            } else if (c == "\"") quoted = 0
            continue
        }
        if (c == "\"") { quoted = 1; previous = "string"; continue }
        if (c == "#") { while (i <= length(s) && substr(s, i, 1) != "\n") i++; continue }
        if (depth && c == "(") parens[depth]++
        if (depth && c == ")" && --parens[depth] == 0) { depth--; quoted = 1; continue }
        if (c == "[" || c == "{") containers[++level] = c
        if (c == "]" || c == "}") { delete containers[level]; level-- }
        if (c ~ /[A-Za-z_]/) {
            token = c
            while (substr(s, i + 1, 1) ~ /[A-Za-z0-9_]/) token = token substr(s, ++i, 1)
            object_key = containers[level] == "{" && (previous == "{" || previous == ",") && substr(s, i + 1) ~ /^[[:space:]]*:[^:]/
            if ((token == "env" && previous != "." && previous != "$" && !object_key) || (token == "ENV" && previous == "$")) return 1
            previous = token
        } else if (c !~ /[[:space:]]/) previous = c
    }
    return 0
}
function check_gh_filter(value) {
    if (filter_reads_environment(value))
        report("gh output filter reads the process environment, including credentials", "select response fields without env or $ENV")
}
function gh_title_option() {
    return (P[1] ~ /^(pr|issue|release)$/ && P[2] ~ /^(create|edit)$/) ||
        (P[1] == "pr" && P[2] == "merge") || (P[1] ~ /^(ssh-key|gpg-key)$/ && P[2] == "add")
}
function gh(A, s, n,    i, w, mutating, k, path, kind) {
    kparse(A, s + 1, n, "XHfFqtR")
    # Only named command pairs use -t for a title or subject rather than an output template.
    kparse(A, s + 1, n, "XHfFqtR", (gh_title_option() ? 2 : 1))
    if (P[1] == "secret") {
        if (P[2] != "set" && P[2] != "delete" && P[2] != "remove")
            report("gh secret " P[2] " reads the repository secret store", "gh secret set NAME (writes nothing to the output); refer to secrets by name only")
        return
    }
    if (P[1] == "auth") {
        if (P[2] == "token") report("gh auth token prints the GitHub token", "gh auth status (without --show-token) to confirm you are signed in")
        else if (P[2] == "status")
            for (i = s + 1; i <= n; i++) if (A[i] == "-t" || A[i] == "--show-token") report("gh auth status --show-token prints the GitHub token", "gh auth status without --show-token")
        return
    }
    if (P[1] == "api") {
        for (k = 2; k <= np; k++) {
            path = endpoint_path(P[k]); kind = sensitive_path(path)
            if (endpoint_uncertain || kind != "") report("gh api endpoint names a protected file", "request only non-credential file contents; list filenames instead")
        }
        mutating = 0
        for (i = s + 1; i < n; i++) if (A[i] == "-X" || A[i] == "--method") { w = toupper(A[i + 1]); if (w == "PUT" || w == "PATCH" || w == "DELETE") mutating = 1 }
        if (!mutating)
            for (k = 2; k <= np; k++)
                if (tolower(P[k]) ~ /(^|\/)secrets([\/?]|$)/) report("gh api " P[k] " reads the repository secret store", "gh secret set NAME for writes; name the secret instead of reading it")
    }
}
function vault(A, s, n) {
    kparse(A, s + 1, n, "")
    if (P[1] == "read" || (P[1] == "kv" && (P[2] == "get" || P[2] == "read")))
        report("vault " P[1] (P[1] == "kv" ? " " P[2] : "") " prints secret values", "vault kv list or vault kv metadata get for the key names; name the path and key in your report")
}
function aws(A, s, n,    i, decrypt) {
    kparse(A, s + 1, n, "")
    if (P[1] == "secretsmanager" && P[2] == "get-secret-value") report("aws secretsmanager get-secret-value prints the secret", "aws secretsmanager list-secrets or describe-secret (metadata only)")
    if (P[1] == "configure" && P[2] == "export-credentials") report("aws configure export-credentials prints the credentials", "aws sts get-caller-identity to confirm who you are")
    if (P[1] == "ssm" && P[2] ~ /^get-parameter/) {
        decrypt = 0
        for (i = s + 1; i <= n; i++) if (A[i] == "--with-decryption") decrypt = 1
        if (decrypt) report("aws ssm " P[2] " --with-decryption prints decrypted parameters", "aws ssm describe-parameters, or get-parameter without --with-decryption")
    }
}
function azure(A, s, n) {
    kparse(A, s + 1, n, "n")
    if (P[1] == "keyvault" && P[2] == "secret" && (P[3] == "show" || P[3] == "download")) report("az keyvault secret " P[3] " prints the secret", "az keyvault secret list, or az keyvault secret show-deleted metadata only; name the secret in your report")
    if (P[1] == "account" && P[2] == "get-access-token") report("az account get-access-token prints a bearer token", "az account show")
}
function gcloud(A, s, n,    k) {
    kparse(A, s + 1, n, "")
    if (P[1] == "secrets" && P[2] == "versions" && P[3] == "access") report("gcloud secrets versions access prints the secret", "gcloud secrets versions list, or gcloud secrets describe (metadata only)")
    if (P[1] == "auth") for (k = 2; k <= np; k++) if (P[k] ~ /^print-(access|identity)-token$/) report("gcloud auth " P[k] " prints a token", "gcloud auth list")
}
# Scans one attached or clustered short option (-ePATTERN, -nePATTERN, -m5, -F:) of a pattern or script tool:
# sc_pat is set when it supplies the pattern or script, sc_skip when its value is the next word.
function scan_short(w, shortvals, b,    i, c, last) {
    sc_pat = 0; sc_skip = 0; last = length(w)
    for (i = 2; i <= last; i++) {
        c = substr(w, i, 1)
        if (c == "e" || (c == "f" && b != "ag")) { sc_pat = 1; sc_skip = (i == last); return }
        if (index(shortvals, c)) { sc_skip = (i == last); return }
        if (b == "sed" && c == "i") return
    }
}
function report_operand(A, k, b, filenames,    kind) {
    kind = operand_kind(A, k, 0, filenames)
    if (kind != "" && matched_file != "") report(b " of " kind " (" matched_file ") prints credentials", "list the directory with ls, then name the exact files; for an env template read the .env.example")
    else if (kind ~ /^an unresolved file name/) report(b " has " kind, "name the exact non-credential file instead of using a variable or command substitution")
    else if (kind != "" && via_pattern) report(b " of a glob that may match " kind " prints credentials", "list the directory with ls, then name the exact files; for an env template read the .env.example")
    else if (kind != "") report(b " of " kind " prints credentials", "name the file and the key you need in your report; ask the user to confirm a value instead of printing it; for an env template read the .env.example")
}
# A jq, yq or awk program that reads the process environment prints every variable, like env and printenv do.
# Every word of the command is judged, with quotes and backslashes removed, so no flag or subcommand layout is parsed:
# an environment-access identifier (env, ENV, ENVIRON, strenv, envsubst, getenv, PROCINFO, SYMTAB) as a whole token refuses the command.
function env_program(b, p,    t) {
    gsub(/[\\"']/, "", p)
    t = " " p " "
    if (t !~ /[^A-Za-z0-9_](env|ENV|ENVIRON|strenv|envsubst|getenv|PROCINFO|SYMTAB)[^A-Za-z0-9_]/) return
    report(b " program reads the process environment, which can hold credentials", "name one non-credential variable with printenv NAME, or test existence with [ -n \"${NAME:-}\" ] && echo set")
}
function recursive_search(A, s, n,    k, j, b, w, c, value) {
    b = base(A[s])
    if (b == "rg" || b == "ag") return 1
    if (b !~ /^(grep|egrep|fgrep)$/) return 0
    for (k = s + 1; k <= n && A[k] != "--"; k++) {
        w = A[k]
        if (w ~ /^--(recursive|dereference-recursive)$/ || w == "--directories=recurse") return 1
        if (w == "--directories") { if (A[++k] == "recurse") return 1; continue }
        if (w ~ /^--/) { if (regex_value(w)) k++; continue }
        if (w !~ /^-./) continue
        for (j = 2; j <= length(w); j++) {
            c = substr(w, j, 1)
            if (c ~ /^[rR]$/) return 1
            if (index("efmABCdD", c)) {
                value = j < length(w) ? substr(w, j + 1) : A[++k]
                if (c == "d" && value == "recurse") return 1
                break
            }
        }
    }
    return 0
}
function literal_directory(w, dir) {
    if (w ~ /^~(\/|$)/) w = ENVIRON["HOME"] substr(w, 2)
    if (w == "" || w ~ /[$`*?\[{}]/ || w ~ /^[-+~]/ || w ~ /[\001\003]/) return dir
    return absolute_path(w, dir)
}
function cwd_at(k,    j, dir) {
    dir = CWD[k]
    for (j = 1; j <= nwrap; j++) dir = literal_directory(WRAP_DIR[j], dir)
    return dir
}
function push_cwd_scope(    k) {
    cwd_depth++; SAVED_COUNT[cwd_depth] = ncd; SAVED_CONDITION[cwd_depth] = cwd_conditional
    PIPE_SCOPE[cwd_depth] = pipe_input || (cwd_depth > 1 && PIPE_SCOPE[cwd_depth - 1])
    for (k = 1; k <= ncd; k++) SAVED_CWD[cwd_depth, k] = CWD[k]
}
function pop_cwd_scope(    k) {
    if (cwd_depth == 0) return
    delete CWD; ncd = SAVED_COUNT[cwd_depth]; cwd_conditional = SAVED_CONDITION[cwd_depth]
    for (k = 1; k <= ncd; k++) CWD[k] = SAVED_CWD[cwd_depth, k]
    effective_dir = CWD[1]; cwd_depth--
}
function change_directory(A, s, n, b,    k, j, w, dir, count, nextdir, seen) {
    if (b == "popd") return
    k = s + 1
    while (k <= n && A[k] ~ /^-[[:alnum:]@]+$/ && A[k] !~ /^-[0-9]+$/) { if (A[k] !~ /^-[L]+$/) link_physical = 1; k++ }
    if (k <= n && A[k] == "--") k++
    w = k <= n ? A[k] : ENVIRON["HOME"]
    if (w !~ /^(\/|\.\.?(\/|$)|~|[-+])/ && (ENVIRON["CDPATH"] != "" || cdpath_set)) link_physical = 1
    for (k = 1; k <= ncd; k++) {
        if (cwd_conditional && !(CWD[k] in seen)) { seen[CWD[k]] = 1; nextdir[++count] = CWD[k] }
        dir = literal_directory(w, CWD[k])
        if (!(dir in seen)) { seen[dir] = 1; nextdir[++count] = dir }
        if (count >= 64) { report("too many possible working directories", "run the command from its own directory without chained cd or pushd"); break }
    }
    delete CWD; ncd = count
    for (j = 1; j <= ncd; j++) CWD[j] = nextdir[j]
    effective_dir = CWD[1]
    count = nlink_possible
    for (k = 1; k <= count; k++) add_link_possible(literal_directory(w, LINK_POSSIBLE[k]))
}
# Any cd or pushd may fail and leave the shell where it was, so every combination of the
# changes so far is a directory a later read may run in.
function add_link_possible(dir) {
    if (dir in LINK_POSSIBLE_SEEN) return
    if (nlink_possible >= 17) { link_overflow = 1; return }
    LINK_POSSIBLE_SEEN[dir] = 1; LINK_POSSIBLE[++nlink_possible] = dir
}
function clear_pipeline() {
    if (cwd_depth > 0 && PIPE_SCOPE[cwd_depth]) return
    delete PF_ROOT; delete PF_MASK; delete PF_DIR; npf = 0
}
function report_mount_read(w, m, dir, b) {
    if (!mount_ancestor(w, m, dir)) return 0
    report(b " recursively reads an ancestor of mounted secrets", "name only non-credential source files or an unrelated directory")
    return 1
}
function read_pending_find(    k) {
    for (k = 1; k <= npf; k++) report_mount_read(PF_ROOT[k], PF_MASK[k], PF_DIR[k], "find")
}
function add_bulk_root(w, m, dir) {
    ROOT[++nr] = w; ROOT_MASK[nr] = m; ROOT_DIR[nr] = dir
}
# One root model for all recursive/bulk readers. ROOT carries sources only; ROOT_DIR captures the cwd at
# that operand, including ordered tar -C switches. Search defaults and find defaults enter the same model.
function bulk_roots(A, s, n, b,    k, j, w, m, dir, ended, enabled, target, skip, value, c, values, key, eq, start, stdin_list, git_search) {
    delete ROOT; delete ROOT_MASK; delete ROOT_DIR; nr = 0; bulk_find = 0; bulk_reads = 1; bulk_search = ""
    dir = effective_dir
    if (b == "git") {
        s = git_options(A, VM, s, n)
        if (!s || A[s] != "grep") return 0
        if (GIT_ROOT != "") dir = join_path(dir, GIT_ROOT)
        regex_slots(A, s, n)
        for (k = s + 1; k <= n; k++) if (RKEY[k] ~ /^--(no-index|untracked)$/) enabled = 1
        if (!enabled) return 0
        b = "grep"; git_search = 1
    } else if (b ~ /^(grep|egrep|fgrep|rg|ag)$/) enabled = recursive_search(A, s, n)
    if (b ~ /^(grep|egrep|fgrep|rg|ag)$/) {
        if (!enabled) return 0
        if (!git_search) regex_slots(A, s, n)
        bulk_search = b
        for (k = s + 1; k <= n; k++) if (k in ROPER) {
            # Git pathspecs can select any descendant; detailed pathspec filtering is not a clean-tree proof.
            if (git_search && A[k] ~ /^[!^:]|[][?*]/) add_bulk_root(".", "u", dir)
            else add_bulk_root(A[k], mask_of(A, k), dir)
            skip = 1
        }
        if (!skip && (b !~ /^(rg|ag)$/ || (!pipe_input && nrt == 0 && !regex_input))) add_bulk_root(".", "u", dir)
        return nr
    }
    if (b == "find") {
        bulk_find = 1; bulk_reads = 0; k = s + 1
        while (k <= n) {
            if (A[k] ~ /^-[HLP]$/ || A[k] ~ /^-O[0-9]+$/) k++
            else if (A[k] == "-D") k += 2
            else break
        }
        for (; k <= n && A[k] !~ /^[-(!]/; k++) add_bulk_root(A[k], mask_of(A, k), dir)
        if (nr == 0) add_bulk_root(".", "u", dir)
        for (; k <= n; k++) if (A[k] ~ /^-(exec|execdir|ok|okdir)$/) bulk_reads = 1
        return nr
    }
    if (b !~ /^(cp|rsync|scp|tar|zip|cpio|diff)$/) return 0
    values = b == "tar" ? "fCXTb" : b == "cp" ? "tS" : b == "scp" ? "PofilJS" : b == "rsync" ? "eBfT" : ""
    for (k = s + 1; k <= n; k++) {
        w = A[k]; m = mask_of(A, k); key = ""; value = ""
        if (w ~ /^[0-9]*[<>]/) { if (w ~ /^[0-9]*[<>]+&?-?$/) k++; continue }
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && w ~ /^--/) {
            eq = index(w, "="); key = eq ? substr(w, 1, eq - 1) : w
            if (key ~ /^--(recursive|archive|create)$/ || (b == "tar" && key ~ /^--(append|update)$/)) enabled = 1
            if (key ~ /^--(directory|target-directory|file|files-from|exclude|include|exclude-from|include-from|filter|rsh|suffix|block-size)$/) value = eq ? substr(w, eq + 1) : A[++k]
        } else if (!ended && (w ~ /^-./ || (b == "tar" && k == s + 1 && w ~ /^[A-Za-z]+$/))) {
            start = w ~ /^-/ ? 2 : 1
            for (j = start; j <= length(w); j++) {
                c = substr(w, j, 1)
                if ((b == "tar" && c ~ /^[cru]$/) || (b == "cpio" && c == "o") || (b !~ /^(tar|cpio)$/ && c ~ /^[rR]$/) || (b ~ /^(cp|rsync)$/ && c == "a")) enabled = 1
                if (index(values, c)) {
                    key = c == "C" ? "--directory" : c == "t" ? "--target-directory" : c == "T" && b == "tar" ? "--files-from" : "--value"
                    value = j < length(w) ? substr(w, j + 1) : A[++k]
                    break
                }
            }
        } else { add_bulk_root(w, m, dir); continue }
        if (key == "--target-directory") target = 1
        if (key == "--directory") {
            dir = literal_directory(value, dir)
        }
        if (key == "--files-from") {
            if (b != "tar") add_bulk_root("\001", "", dir)
            else if (value == "-") stdin_list = 1
        }
    }
    if (!enabled) { nr = 0; return 0 }
    if (b ~ /^(cp|rsync|scp)$/ && !target && nr > 0) nr--
    if (b == "zip" && nr > 0) { for (k = 1; k < nr; k++) { ROOT[k] = ROOT[k + 1]; ROOT_MASK[k] = ROOT_MASK[k + 1]; ROOT_DIR[k] = ROOT_DIR[k + 1] } nr-- }
    if (pipe_input && (b == "cpio" || stdin_list)) read_pending_find()
    return nr
}
# Preserve quoted bytes; only simple unquoted pathname patterns are expanded by the scanner.
function search_glob(w, m,    i, c, mk, j, body, pattern) {
    for (i = 1; i <= length(w); i++) {
        c = substr(w, i, 1); mk = tolower(substr(m, i, 1))
        if (mk == "c" || (c == "$" && mk != "l")) return ""
        if (mk != "u") { pattern = pattern c; continue }
        if (c ~ /[{}()]/ || glob_negation(w, i)) return ""
        if (c == "*") {
            if (pattern ~ /\004$/) return ""
            pattern = pattern "\004"
        } else if (c == "?") pattern = pattern "\005"
        else if (c == "[") {
            j = bracket_end(w, i)
            if (!j) return ""
            body = substr(w, i + 1, j - i - 1)
            if (body ~ /[\/$]/ || tolower(substr(m, i, j - i + 1)) ~ /[^u]/) return ""
            pattern = pattern "\006" body "\007"; i = j
        } else pattern = pattern c
    }
    return pattern
}
function search_tree_root(w, m, dir,    prefix, bare, pattern) {
    if (w == "-" || w == "") return ""
    if (w ~ /^~/ && tolower(substr(m, 1, 1)) == "u") {
        if (w !~ /^~(\/|$)/ || ENVIRON["HOME"] !~ /^\//) return "?"
        prefix = ENVIRON["HOME"]; w = substr(w, 2); m = substr(m, 2)
    } else if (w !~ /^\//) {
        if (ENVIRON["GS_CWD"] !~ /^\//) return expands(w, m) ? "?" : ""
        bare = dir; prefix = dir "/"
    }
    if (!expands(w, m)) return " literal " shell_quote(prefix w) " '' ''"
    if (ENVIRON["GS_GLOB_SAFE"] != "1" || (prefix w) ~ /[\001-\007]/) return "?"
    pattern = search_glob(w, m)
    if (pattern == "") return "?"
    return " glob " shell_quote(prefix pattern) " " shell_quote(prefix w) " " shell_quote(bare)
}
function incomplete_search() { return " recursive search could not be checked within the directory scan limits" }
function probe_search_trees(b, hidden, follow, filters, roots,    cmd, line, found, clean, status) {
    if (roots == "") return ""
    cmd = "NODE_OPTIONS= NODE_PATH= node -e " shell_quote(ENVIRON["GS_SEARCH_TREE_PROGRAM"]) " -- " \
        search_entries " " b " " hidden " " follow filters " --" roots " 2>/dev/null"
    while ((cmd | getline line) > 0) {
        if (line ~ /^[0-9]+:(clean|incomplete)$/ && line + 0 <= search_entries) {
            search_entries = line + 0; clean = line ~ /:clean$/
        } else if (!found && line ~ /^\// && sensitive_path(line, 0, 1) != "") found = 1
    }
    status = close(cmd)
    if (found) return " recursively searches a tree containing credential files"
    if (status != 0 || !clean) return incomplete_search()
    return ""
}
function check_search_trees(A, s, n, b, roots, mounted, unresolved,    k, key, value, m, filters, hidden, follow, unignored, loose, positive, names_only, result) {
    if (b == "") return
    hidden = 0; follow = 0; unignored = 0
    if (b == "rg") {
        loose = gsub(/u/, "&", regex_short)
        hidden = (loose >= 2 || index(regex_short, ".") > 0); unignored = (loose >= 1); follow = (regex_short ~ /L/)
    } else if (b == "ag") {
        hidden = regex_short ~ /u/; unignored = regex_short ~ /[auU]/; follow = (regex_short ~ /f/)
    } else follow = (regex_short ~ /R/)
    for (k = s + 1; k <= n; k++) {
        if (!(k in RKEY)) continue
        key = RKEY[k]; value = substr(A[RINDEX[k]], ROFF[k] + 1); m = substr(mask_of(A, RINDEX[k]), ROFF[k] + 1)
        if (b == "rg") {
            if (key ~ /^--pre(-glob)?$/) report("rg preprocessor options can run code on files before searching them", "use rg without --pre or --pre-glob")
            if (key == "--files") names_only = 1
            if (key == "--hidden") hidden = 1
            if (key ~ /^--no-ignore($|-)/ && key != "--no-ignore-case") unignored = 1
            if (key == "--follow") follow = 1
            if (key !~ /^--(glob|iglob)$/) continue
        } else if (b == "ag") {
            if (key == "--hidden" || key == "--unrestricted") hidden = 1
            if (key ~ /^--(all-types|unrestricted|skip-vcs-ignores)$/) unignored = 1
            if (key == "--follow") follow = 1
            continue
        } else {
            if (key == "--dereference-recursive") follow = 1
            if (key !~ /^--(include|exclude|exclude-dir)$/) continue
        }
        if (expands(value, m)) continue
        if (b == "rg") {
            if (substr(value, 1, 1) == "!") filters = filters " " shell_quote((key == "--iglob" ? "iexclude=" : "exclude=") substr(value, 2))
            else { positive = 1; filters = filters " " shell_quote((key == "--iglob" ? "iinclude=" : "include=") value) }
        } else filters = filters " " shell_quote((key == "--exclude-dir" ? "directory" : substr(key, 3)) "=" value)
    }
    if (mounted || names_only || (b ~ /^(rg|ag)$/ && !hidden && !unignored && !positive && !follow)) return
    result = unresolved ? incomplete_search() : probe_search_trees(b, hidden ? 1 : 0, follow ? 1 : 0, filters, roots)
    if (result != "") report(b result, "use plain rg (skips hidden and ignored files), or for grep add --exclude or --exclude-dir for the credential files")
    # A resolved pathname glob does not need the older probe. Preserve its conservative check for follow modes.
    BULK_SCAN = !follow && !unresolved && roots != ""
}
function check_bulk_roots(A, s, n, b,    k, d, mounted, unresolved, roots, root) {
    BULK_SCAN = 0
    for (d = 1; d <= ncd; d++) {
        effective_dir = cwd_at(d)
        bulk_roots(A, s, n, b)
        for (k = 1; k <= nr; k++) {
            if (ROOT[k] == "-") continue
            if (bulk_find) { PF_ROOT[++npf] = ROOT[k]; PF_MASK[npf] = ROOT_MASK[k]; PF_DIR[npf] = ROOT_DIR[k] }
            if (bulk_reads && report_mount_read(ROOT[k], ROOT_MASK[k], ROOT_DIR[k], b)) mounted = 1
            if (bulk_search != "") {
                root = search_tree_root(ROOT[k], ROOT_MASK[k], ROOT_DIR[k])
                if (root == "?") unresolved = 1
                else roots = roots root
            }
        }
    }
    check_search_trees(A, s, n, bulk_search, roots, mounted, unresolved)
    effective_dir = CWD[1]
}
function reader(A, s, n,    b, k, w, mode, havepat, need, afterdd, kind, valued, valued2, shortvals, filenames) {
    b = base(A[s]); mode = ""; valued = " "; valued2 = " "; shortvals = ""
    if (b == "sed") {
        sed_slots(A, s, n)
        for (k = s + 1; k <= n; k++) if (!(k in SED_DATA) && A[k] !~ /^-/) report_operand(A, k, b, 0)
        return
    }
    if (b == "busybox") { if (base(A[s + 1]) == "awk") reader(A, s + 1, n); return }
    if (b ~ /^(awk|gawk|mawk|nawk|jq|yq|gojq|jaq)$/) for (k = s + 1; k <= n; k++) env_program(b, A[k])
    if (b ~ /^(rg|grep|egrep|fgrep)$/) {
        for (k = s + 1; k <= n; k++) if (A[k] == "-l" || (b != "rg" && A[k] == "-L") || A[k] ~ /^--files-with(out)?-match(es)?$/) filenames = 1
        for (k = s + 1; k <= n; k++) if (A[k] ~ /^-/ && ((b == "rg" && A[k] == "-L") || A[k] !~ /^(-[lL]|--files-with(out)?-match(es)?|--|-e|-F|--fixed-strings)$/)) filenames = 0
    }
    if (b ~ /^(grep|egrep|fgrep|rg|ag)$/) { mode = "pattern"; shortvals = (b ~ /^(grep|egrep|fgrep)$/) ? "mABCdD" : (b == "rg") ? "mABCdjEMrgtT" : "ABCGgmpW"; valued = " --glob --type --type-not --max-count --include --exclude --exclude-dir --context --after-context --before-context --max-depth --threads " }
    else if (b ~ /^(sed|awk|gawk|mawk|nawk|jq|yq|gojq|jaq)$/) { mode = "script"; shortvals = "vF"; valued = " --indent "; valued2 = " --arg --argjson --slurpfile --rawfile " }
    # The first operand is the pattern or script unless -e/-f/--regexp/--file/--expression supplies it; only the rest are files.
    havepat = 0
    if (mode != "") for (k = s + 1; k <= n; k++) {
        w = A[k]
        if (w == "--") break
        if (w ~ /^--(regexp|file|expression|from-file)(=|$)/) havepat = 1
        else if (w ~ /^-[a-zA-Z]/) { scan_short(w, shortvals, b); if (sc_pat) havepat = 1 }
    }
    need = (mode != "" && !havepat); afterdd = 0
    for (k = s + 1; k <= n; k++) {
        w = A[k]
        if (w == "--" && !afterdd) { afterdd = 1; continue }
        if (!afterdd && substr(w, 1, 1) == "-" && length(w) > 1) {
            if (mode != "" && w ~ /^-[a-zA-Z]/) { scan_short(w, shortvals, b); if (sc_skip) k++ }
            else if (mode != "" && (w ~ /^--(regexp|file|expression|from-file)$/ || index(valued, " " w " "))) k++
            else if (index(valued2, " " w " ")) {
                # --rawfile/--slurpfile name a file that is read, so it is judged like any other operand.
                if (w ~ /^--(raw|slurp)file$/ && k + 2 <= n) report_operand(A, k + 2, b, filenames)
                k += 2
            }
            continue
        }
        if (need) { need = 0; continue }
        if (BULK_SCAN && (k in ROPER) && expands(w, mask_of(A, k))) continue
        report_operand(A, k, b, filenames)
    }
}

function drop_redirects(A, s, n,    k, m, w) {
    m = s
    for (k = s + 1; k <= n; k++) {
        w = A[k]
        if (w ~ /^[0-9]*[<>]/) { if (w ~ /^[0-9]*[<>]+&?-?$/) k++; continue }
        A[++m] = w
    }
    return m
}
# A static path pattern keeps its prefix through brace expansion and globbing. No part can
# split into an independent word. For `#` repetition, require a literal directory and a
# literal suffix atom before the first `#`, so the repetition cannot consume the prefix.
function anchored_copy_pattern(w, m, translated) {
    if (translated || m !~ /^[uUdDlL]+$/ || w !~ /^[a-zA-Z0-9_.\/][][a-zA-Z0-9_.*?,\/{}#-]*$/) return 0
    return !index(w, "#") || w ~ /^\/?([a-zA-Z0-9_.][a-zA-Z0-9_.-]*\/)+[a-zA-Z0-9_.-]+#/
}
# Inspect decoded words with their quote/escape masks. A glob must retain a literal first
# character other than `-`; an empty quote or an option terminator contributes no character.
function copy_glob_risky(w, m, translated,    k, c, mk, glob, unstable, first) {
    first = substr(w, 1, 1)
    unstable = translated || first == "-" || tolower(substr(m, 1, 1)) == "u" && first == "~"
    for (k = 1; k <= length(w); k++) {
        c = substr(w, k, 1); mk = tolower(substr(m, k, 1))
        if (mk == "c" || c == "$" && mk != "l") unstable = 1
        if (mk != "u") continue
        if (c ~ /[{#]/) unstable = 1
        # Do not dismiss an active `[` from the decoded spelling: an escaped member can
        # look like a class opener even when the shell sees an ordinary bracket expression.
        if (c ~ /[*?^(]/ || c == "[" || glob_negation(w, k)) {
            glob = 1
            if (k == 1 || c == "(" && k == 2 && tolower(substr(m, 1, 1)) == "u" && first ~ /[+!@]/) unstable = 1
        }
    }
    return glob && unstable && !anchored_copy_pattern(w, m, translated)
}
function simple_copy_pattern(w, m) { return length(w) <= 128 && w ~ /^[*?][a-zA-Z0-9._*?-]*$/ && m ~ /^u+$/ }
function copy_word_expands(w, m,    k) {
    if (expands(w, m)) return 1
    for (k = 1; k <= length(w); k++) if (tolower(substr(m, k, 1)) == "u" && substr(w, k, 1) ~ /[#^]/) return 1
    return 0
}
# Keep value-free flags aligned with the copy schemas in the shell-write guard. This
# only establishes operand roles for the metadata exception, not permission to copy.
function copy_value_free_flag(w, b) {
    if (b == "cp") return w ~ /^-[rRaTpfvniuLPHdl]+$/ || w ~ /^--(archive|recursive|no-target-directory|force|verbose|no-clobber|update)$/
    return w ~ /^-[rapvniuLPHdzctgoDlq]+$/ || w ~ /^--(archive|recursive|force|verbose|update|compress|times|perms|ignore-existing|existing|dry-run|delete|delete-before|delete-during|delete-delay|delete-after|delete-excluded)$/
}
# Establish source roles only for a plain invocation with known option arity and a fixed destination.
function copy_source_start(A, s, n, b,    k, w) {
    if (s != 1 || n != nw || W[1] != b || WM[1] !~ /^u+$/ || qi != 1 || commands != 1 ||
        filter_compound || complex || nwrap || ENVIRON["GS_GLOB_SAFE"] != "1" || ENVIRON["GS_CWD"] !~ /^\//) return 0
    for (k = s + 1; k < n; k++) {
        w = A[k]
        if (expands(w, mask_of(A, k)) || VT[k]) break
        if (w == "--") { k++; break }
        if (!copy_value_free_flag(w, b)) break
    }
    return k < n ? k : 0
}
function copy_glob_probe(patterns,    cmd, line, result, complete, status) {
    cmd = "NODE_OPTIONS= NODE_PATH= node -e " shell_quote(ENVIRON["GS_COPY_GLOB_PROGRAM"]) " -- " \
        shell_quote(ENVIRON["GS_CWD"]) patterns " 2>/dev/null"
    result = cmd | getline line
    if (result == 1 && line ~ /^OK:[0-9][0-9]?[0-9]?$/ && substr(line, 4) + 0 <= 200) complete = (cmd | getline line) == 0
    status = close(cmd)
    return complete && status == 0
}
function copy_globs_safe(A, s, n, b,    k, w, m, start, patterns, count) {
    for (k = s + 1; k <= n; k++) {
        w = A[k]; m = mask_of(A, k)
        # The tokenizer separates input operators and their targets; quoted lookalikes are arguments.
        if (w ~ /^[0-9]*[<>]+&?-?$/ && m ~ /^u+$/) { k++; continue }
        if (!copy_glob_risky(w, m, VT[k])) continue
        if (!simple_copy_pattern(w, m) || VT[k]) return 0
        if (!start) start = copy_source_start(A, s, n, b)
        if (!start || k < start || k == n || ++count > 16) return 0
        patterns = patterns " " shell_quote(w)
    }
    if (!count) return 1
    for (k = start; k <= n; k++) {
        w = A[k]; m = mask_of(A, k)
        if (w ~ /^[-~]/ || w == "" || VT[k]) return 0
        if (!copy_word_expands(w, m)) continue
        if (k == n || !(simple_copy_pattern(w, m) || anchored_copy_pattern(w, m, VT[k]))) return 0
    }
    return copy_glob_probe(patterns)
}
function transfer_files(A, s, n, b,    k, last, options, kind, w, eq, off, ended, m, token_dir, normalized) {
    for (k = s + 1; k <= n; k++) if (A[k] ~ /^-./) options = 1
    last = n
    if (b ~ /^(cp|mv|ln)$/ && !options && n == s + 2 && !expands(A[n], mask_of(A, n))) last--
    for (k = s + 1; k <= last; k++) {
        w = A[k]; off = 0
        if (!ended && w == "--") { ended = 1; continue }
        if (!ended && w ~ /^-./) {
            eq = index(w, "=")
            if (w ~ /^--/ && eq) off = eq
            else if (!expands(w, mask_of(A, k))) continue
        }
        m = mask_of(A, k); normalized = without_trailing_slashes(w)
        token_dir = (b == "mv" || (b ~ /^(cp|rsync|scp)$/ && normalized != w)) && s == 1 && !off && literal_word(w, m) && !expands(w, m) ? token_directory(w) : 0
        kind = token_dir ? sensitive_path(normalized, 1) : operand_kind(A, k, off, 0, 1)
        if (kind == "" && token_dir == 2) kind = "a token directory"
        if (kind != "") report(b " reads " kind, "name only non-credential source files")
    }
}
# A revision can contain punctuation that the shell resolver treats as glob or brace syntax.
# Recognize only simple refs, ancestry suffixes, reflog selectors and ranges with no runtime text.
function git_revision(w, m,    ref) {
    if (m ~ /[cC]/ || w !~ /[~^]|@[{]|[.][.]/) return 0
    ref = "[A-Za-z0-9_/][A-Za-z0-9_/-]*([.][A-Za-z0-9_/-]+)*"
    ref = "(" ref "([~^][0-9]*)*|(" ref ")?@[{]([0-9]+|u|upstream)[}])"
    return w ~ ("^" ref "([.][.][.]?" ref ")?$")
}
# A revision-shaped operand can name a credential backup on disk.
function git_backup_kind(w,    kind) {
    do {
        kind = sensitive_path(w)
        if (kind != "") return kind
    } while (sub(/([~^][0-9]*|@[{]([0-9]+|u|upstream)[}])$/, "", w))
    return ""
}
function git_revision_kind(w,    refs, count, k, kind) {
    if (!index(w, "..")) return git_backup_kind(w)
    kind = sensitive_path(w)
    if (kind != "") return kind
    count = split(w, refs, /[.][.][.]?/)
    for (k = 1; k <= count; k++) {
        kind = git_backup_kind(refs[k])
        if (kind != "") return kind
    }
    return ""
}
# Git grep reuses pattern/file separation; ls-files never reaches this content path.
function git_content(A, s, n,    start, subcommand, k, w, kind, ended, pathspec, m, local_add, cwd, tree, gitdir, operands, count, d, dir, j, glob, no_index, revision) {
    start = s; s = git_options(A, VM, s, n)
    if (!s) {
        report("Git global options or subcommand cannot be resolved", "use an explicit subcommand and literal Git directory options")
        return
    }
    subcommand = A[s]; cwd = GIT_CWD; tree = GIT_ROOT; gitdir = GIT_DIR
    if (subcommand == "diff")
        for (k = s + 1; k <= n && A[k] != "--"; k++)
            if (A[k] == "--no-index") { no_index = 1; break }
    if (subcommand ~ /^(add|checkout|restore|rm|mv|diff|log|show|cat-file)$/) {
        for (k = s + 1; k <= n; k++) {
            if (!ended && A[k] == "--") { ended = 1; continue }
            pathspec = ended || subcommand ~ /^(add|checkout|restore|rm|mv)$/
            w = A[k]; m = mask_of(A, k)
            local_add = start == 1 && subcommand == "add" && literal_word(w, m) && !expands(w, m)
            revision = !pathspec && !no_index && git_revision(w, m)
            kind = git_path_kind(w, pathspec || no_index, 0, local_add, tree)
            if (kind == "" && revision) kind = git_revision_kind(w)
            if (kind == "" && no_index && (ended || w !~ /^-/) && w ~ /[~^]|@[{]/) kind = git_backup_kind(w)
            if (kind == "" && !revision && expands(w, m))
                kind = operand_kind(A, k, w ~ /^--[^=]*=/ ? index(w, "=") : 0)
            # Git also interprets quoted pathspec wildcards. Model a basename pattern without evaluating it.
            if (kind == "" && pathspec && w !~ /^-/ && w ~ /[*?\[]/) {
                glob = w; gsub(/[^*?\[]/, "l", glob); gsub(/[*?\[]/, "u", glob)
                resolve(w, glob)
                for (j = 1; j <= nalt; j++) if (token_glob(base(ALT[j]))) { kind = "a token file"; break }
            }
            if (kind != "") report("git " subcommand " names " kind, "name only non-credential source files; list filenames with git ls-files")
        }
    }
    if (subcommand == "grep") reader(A, s, n)
    if (tree != "" || gitdir != "") {
        for (k = s + 1; k <= n; k++) if (relative_link_word(A[k]) && (subcommand != "grep" || k in ROPER)) operands[++count] = A[k]
        for (d = 1; d <= nlink_possible; d++) {
            dir = LINK_POSSIBLE[d]
            for (j = 1; j <= nwrap; j++) dir = literal_directory(WRAP_DIR[j], dir)
            if (gitdir != "" && sensitive_path(join_path(join_path(dir, cwd), gitdir)) != "")
                report("Git directory may contain credentials", "use a non-credential Git directory")
            if (tree == "") continue
            dir = join_path(dir, tree)
            if (sensitive_path(without_trailing_slashes(dir)) != "") report("Git work directory may contain credentials", "use a non-credential work directory")
            if (count) check_links_in(operands, count, dir)
        }
    }
    if (subcommand !~ /^(grep|show|cat-file)$/) return
    for (k = s + 1; k <= n; k++) {
        if (subcommand == "grep" && !(k in ROPER)) continue
        w = tolower(A[k]); sub(/^.*[\/:]/, "", w)
        if (w == "secrets.json") report("git " subcommand " of a credentials file prints credentials", "name only non-credential source files; list filenames with git ls-files")
    }
}
function preload_name(name) {
    return name ~ /^(NODE_OPTIONS|PERL5OPT|PERL5LIB|PERLLIB|RUBYOPT|RUBYLIB|PYTHONSTARTUP|PYTHONPATH|PYTHONUSERBASE|PYTHONHOME|RIPGREP_CONFIG_PATH)$/
}
# Track only assignments in parsed binding positions. Do not evaluate expansions or source an rc file.
function preload_assignment(preload, w, m,    eq, name, append, value) {
    eq = index(w, "="); name = substr(w, 1, eq - 1); append = sub(/\+$/, "", name)
    if (!preload_name(name)) return
    value = substr(w, eq + 1)
    if (expands(value, substr(m, eq + 1)) || append) value = "\001"
    preload[name] = value
}
function remember_preload(A, s, n, b,    k, exported, w) {
    if (b !~ /^(export|declare|typeset|readonly|local)$/) return
    exported = b == "export"
    for (k = s + 1; k <= n; k++) {
        w = A[k]
        if (w ~ /^-[[:alpha:]]*[pf][[:alpha:]]*$/) return
        if (w ~ /^-[[:alpha:]]*x[[:alpha:]]*$/) { exported = 1; continue }
        if (is_assign(w)) preload_assignment(EARLIER_PRELOAD, w, mask_of(A, k))
        else if (exported && preload_name(w) && !(w in EARLIER_PRELOAD)) EARLIER_PRELOAD[w] = "\001"
    }
}
function check_preload(preload, b,    names, keys, k, name, value) {
    if (b == "rg") {
        name = "RIPGREP_CONFIG_PATH"
        if ((name in preload ? preload[name] : EARLIER_PRELOAD[name]) != "")
            report("rg configuration can widen the search or run a preprocessor", "remove RIPGREP_CONFIG_PATH from this command")
        return
    }
    if (b ~ /^node(js)?$/) names = "NODE_OPTIONS"
    else if (b == "perl") names = "PERL5OPT PERL5LIB PERLLIB"
    else if (b == "ruby") names = "RUBYOPT RUBYLIB"
    else if (b ~ /^python[0-9.]*$/) names = "PYTHONSTARTUP PYTHONPATH PYTHONUSERBASE PYTHONHOME"
    if (names == "") return
    split(names, keys, " ")
    for (k = 1; k in keys; k++) {
        name = keys[k]; value = name in preload ? preload[name] : EARLIER_PRELOAD[name]
        if (value == "") continue
        if (name == "NODE_OPTIONS" && value != "\001" && value !~ /(^|[[:space:]"])(-r|--(require|import|loader|experimental[-_]loader)([[:space:]"=]|$))/) continue
        report(name " can load code before the interpreter command is checked", "remove the interpreter preload setting from this command")
        return
    }
}
function env_command_start(A, s, n, unwrap, preload,    w, dir) {
    while (s <= n) {
        w = A[s]
        if (is_assign(w)) {
            if (unwrap) { if (protected_config(w)) config_report(); preload_assignment(preload, w, mask_of(A, s)) }
            s++
        }
        else if (w ~ /^[0-9]*[<>]/) s += (w ~ /^[0-9]*[<>]+&?-?$/) ? 2 : 1
        else if (w == "-C" || w == "--chdir" || w ~ /^(--chdir=|-C.)/) {
            if (w == "-C" || w == "--chdir") { dir = A[s + 1]; s += 2 }
            else { dir = substr(w, w ~ /^--chdir=/ ? 9 : 3); s++ }
            if (unwrap) { WRAP_DIR[++nwrap] = dir; note_link_wrap(dir) }
        } else if (w == "-u" || w == "-S" || w == "--unset" || w == "--split-string") s += 2
        else if (substr(w, 1, 1) == "-") s++
        else break
    }
    return s
}
# Classify resolved paths, or use the existing protected stems for an active pattern.
# An unbound variable or a bare glob is not by itself a protected operand (`ls *`).
function check_metadata_reader(A, s, n, b,    k, w, eq, kind) {
    if (metadata_options(A, VM, VT, s, n, b)) return
    for (k = s + 1; k <= n; k++) {
        w = A[k]; eq = w ~ /^--[^=]*=/ ? index(w, "=") : 0
        kind = operand_kind(A, k, eq, 1, 1, 1)
        if (kind == "" && expands(w, mask_of(A, k)) && stem_scan(w, "raw", "expanding") != "") kind = "a possible protected file"
        if (kind != "") {
            report(b " options are not supported for " kind, "use only known metadata options and literal paths, or prefix path globs with ./")
            return
        }
    }
}
function analyze(A, s, n,    w, b, k, names, p, config, get, show, first, dump_only, preload) {
    # Preserve decoded evidence before search-pattern, Git-path and source/template exemptions.
    for (k = s; k <= n; k++) if (interpreter_hit(A[k]) != "") INLINE_HIT = 1
    nrt = 0; nwrap = 0; delete REDIRECT_TOKENS; delete ROFF; first = s
    while (s <= n) {
        w = A[s]; b = base(w)
        if (is_assign(w)) { if (protected_config(w)) config_report(); preload_assignment(preload, w, mask_of(A, s)); s++; continue }
        if (w ~ /^[0-9]*[<>]/) { note_redirect(A, s); s += (w ~ /^[0-9]*[<>]+&?-?$/) ? 2 : 1; continue }
        if (b in KW) { s++; continue }
        if (b == "command" || b == "builtin") { s++; if (s <= n && (A[s] == "-v" || A[s] == "-V")) return; if (s <= n && A[s] == "-p") s++; if (A[s] == "--") s++; continue }
        if (b == "sudo" || b == "doas") { s = skipopts(A, s + 1, n, "ugChprtUD"); continue }
        if (b == "xargs") { read_pending_find(); s = skipopts(A, s + 1, n, "IniPLdsEa"); continue }
        if (b == "timeout") { s = skipopts(A, s + 1, n, "ks") + 1; continue }
        if (b == "nice" || b == "watch") { s = skipopts(A, s + 1, n, "n"); continue }
        if (b == "nohup" || b == "time" || b == "exec" || b == "setsid") { s = skipopts(A, s + 1, n, ""); continue }
        if (b == "rtk") { s++; if (s <= n && base(A[s]) == "proxy") s++; continue }
        # These wrappers add only the no-command/no-name environment dump checks.
        if (b == "stdbuf") {
            k = skipopts(A, s + 1, n, "ioe")
            if (base(A[k]) ~ /^(env|printenv)$/) { dump_only = 1; s = k; continue }
        }
        if (b == "busybox" && A[s + 1] ~ /^(env|printenv)$/) { dump_only = 1; s++; continue }
        if (b == "env") {
            s = env_command_start(A, s + 1, n, !dump_only, preload)
            if (s > n) { report("env with no command prints the whole environment, including credentials (env | ... is blocked too)", "printenv NAME for one variable that is not a credential, or [ -n \"${NAME:-}\" ] && echo set to test that a variable exists"); return }
            if (dump_only) return
            continue
        }
        break
    }
    if (s > n) {
        for (k = first; k <= n; k++) if (is_assign(A[k])) {
            set_var(A[k], mask_of(A, k)); preload_assignment(EARLIER_PRELOAD, A[k], mask_of(A, k))
        }
        return
    }
    if (expands(A[s], mask_of(A, s))) return dyn_command(A, s, n)
    b = base(A[s])
    remember_preload(A, s, n, b)
    if (b == "rg" || interpreter_name(b)) check_preload(preload, b)
    if (interpreter_name(b)) interpreter_invocation(A, s, n, b)
    if (b == "cd" || b == "pushd" || b == "popd") { change_directory(A, s, n, b); return }
    check_bulk_roots(A, s, n, b)
    if (b == "git") git_content(A, s, n)
    if (metadata_reader(b)) check_metadata_reader(A, s, n, b)
    shell_config(A, s, n, b)
    collect_bindings(A, s, n, b)
    if (b == "for" || b == "select" || b == "unset") return
    if (b == "find") return
    if (b == "dd") {
        for (k = s + 1; k <= n; k++) if (A[k] ~ /^if=/ && (config = operand_kind(A, k, 3)) != "") report("dd reads " config, "name only a non-credential input file")
        return
    }
    if (b ~ /^(cp|rsync)$/ && !copy_globs_safe(A, s, n, b))
        report(b " glob can supply an option", "use literal paths or prefix the glob with ./ to retain a non-option first character")
    if (b ~ /^(cp|mv|ln|rsync|scp|tar|zip)$/) { transfer_files(A, s, n, b); return }
    if (b ~ /^(export|declare|typeset|local|readonly)$/) for (k = s + 1; k <= n; k++) if (is_assign(A[k])) set_var(A[k], mask_of(A, k))
    if (b == "bash" || b == "sh" || b == "zsh" || b == "dash" || b == "ksh") { if (pipe_input || (cwd_depth > 0 && PIPE_SCOPE[cwd_depth])) read_pending_find(); shell_invocation(A, s, n); return }
    if (b == "eval") { p = ""; for (k = s + 1; k <= n; k++) p = p " " A[k]; enqueue(p); return }
    if (b == "kubectl" || b == "oc") return kube(A, s, n)
    if (b == "docker" || b == "podman" || b == "nerdctl") return dock(A, s, n)
    if (b == "docker-compose") { delete T; T[1] = "docker"; T[2] = "compose"; for (k = s + 1; k <= n; k++) T[k - s + 2] = A[k]; return dock(T, 1, n - s + 2) }
    if (b == "gh") return gh(A, s, n)
    if (b == "vault") return vault(A, s, n)
    if (b == "aws") return aws(A, s, n)
    if (b == "az") return azure(A, s, n)
    if (b == "gcloud") return gcloud(A, s, n)
    if (b == "pulumi") {
        for (k = s + 1; k <= n; k++) if (A[k] ~ /^--show-secrets/) report("pulumi --show-secrets prints decrypted secrets", "pulumi config / pulumi stack output without --show-secrets (secrets stay masked)")
        return
    }
    # `cratis config get` prints a secret as [secret]; --show-secret resolves it through the secrets provider.
    if (b == "cratis") {
        config = 0
        for (k = s + 1; k <= n; k++) {
            if (A[k] == "config") config = 1
            else if (config && A[k] == "get") get = 1
            if (A[k] ~ /^--show-secret/) show = 1
        }
        if (config && get && show) report("cratis config get --show-secret prints a decrypted secret", "cratis config get without --show-secret (a secret prints as [secret]); name the key in your report")
        return
    }
    # A redirect is not a variable name: `printenv > f` and `export > f` still dump the whole environment.
    if (b == "printenv" || b == "export" || b == "declare" || b == "typeset") n = drop_redirects(A, s, n)
    if (b == "printenv") {
        names = 0
        for (k = s + 1; k <= n; k++) {
            if (substr(A[k], 1, 1) == "-") continue
            names++
            if (!dump_only && tolower(A[k]) ~ /token|secret|key|pass|pwd|credential|auth|cert|conn|dsn/) report("printenv " A[k] " prints a credential", "[ -n \"${" A[k] ":-}\" ] && echo set, which confirms it exists without printing it")
        }
        if (names == 0) report("printenv with no variable name prints the whole environment, including credentials", "printenv with the one non-credential variable you need, e.g. printenv HOME")
        return
    }
    if (b == "export") {
        names = 0; p = 0
        for (k = s + 1; k <= n; k++) { if (A[k] == "-p") p = 1; else if (substr(A[k], 1, 1) != "-") names++ }
        if (p || names == 0) report("export with no variable name prints the whole environment, including credentials", "printenv with the one non-credential variable you need")
        return
    }
    if (b == "declare" || b == "typeset") {
        p = 0
        for (k = s + 1; k <= n; k++) {
            w = A[k]
            if (w == "--" && k == n) break
            # Names (including assignments) and function listings do not dump variable values.
            if (w !~ /^[-+][aAgiIlnprtux]+$/) return
            if (w ~ /^-.*[px]/) p = 1
        }
        if (p) report(b " -p/-x with no variable name prints the whole environment, including credentials", "printenv with the one non-credential variable you need")
        else report(b " with no variable name lists variable values, including credentials", "printenv with the one non-credential variable you need")
        return
    }
    if (b ~ /^(cat|tac|nl|less|more|head|tail|bat|batcat|strings|xxd|od|hexdump|cut|sort|uniq|base64|wc|grep|egrep|fgrep|rg|ag|sed|awk|gawk|mawk|nawk|busybox|jq|yq|gojq|jaq)$/) {
        reader(A, s, n)
        for (k = 1; k <= nrt; k++) {
            if (REDIRECT_TOKENS[k] > n || operand_kind(A, REDIRECT_TOKENS[k], ROFF[k]) == "") continue
            report(b " of " operand_kind(A, REDIRECT_TOKENS[k], ROFF[k]) " through an input redirection prints credentials", "name the file and the key you need in your report; ask the user to confirm a value instead of printing it; for an env template read the .env.example")
        }
    }
}

BEGIN {
    SQ = "\047"
    split("namespace context kubeconfig server cluster user as as-group selector field-selector container label-columns sort-by request-timeout filename kustomize template chunk-size token env env-file workdir host config project-name file profile detach-keys log-level method header field raw-field jq repo hostname input region query endpoint-url vault-name subscription resource-group name id version project secret account", L, " ")
    for (i in L) LV["--" L[i]] = 1
    delete L; split("! { } if then else elif do while until", L, " ")
    for (i in L) KW[L[i]] = 1
    delete L; split("pods po pod deployments deployment deploy statefulsets statefulset sts daemonsets daemonset ds jobs job cronjobs cronjob cj configmaps configmap cm replicasets replicaset rs replicationcontrollers rc all", L, " ")
    for (i in L) SENS[L[i]] = 1
    # Decoding tables for $'...' strings, and the names a pattern is probed against.
    for (i = 1; i < 256; i++) { CH[i] = sprintf("%c", i); ORD[CH[i]] = i }
    delete L; split("0 1 2 3 4 5 6 7 8 9 a b c d e f", L, " ")
    for (i = 1; i <= 16; i++) HEX[L[i]] = i - 1
    delete L; split("a b e E f n r t v", L, " "); split("7 8 27 27 12 10 13 9 11", L2, " ")
    for (i = 1; i <= 9; i++) ESC[L[i]] = L2[i] + 0
    ESC["\\"] = 92; ESC["\047"] = 39; ESC["\""] = 34; ESC["?"] = 63
    nprobe = split(".env .env.local .env.production .envrc id_rsa id_ed25519 id_ecdsa id_dsa credentials token token.json tokens.json github_token .netrc .npmrc .pypirc .pgpass .git-credentials kubeconfig", PROBE, " ")
    stores = ".config/gh/hosts.yml .config/hub .config/gcloud/credentials.db .config/op/config .nuget/nuget/nuget.config .m2/settings.xml"
    nprobe2 = split(".kube/config .aws/credentials .docker/config.json /proc/1/environ /run/secrets/token /var/run/secrets/token " stores, PROBE2, " ")
    for (i = 1; i <= nprobe2; i++) if (PROBE2[i] ~ /^\/(var\/)?run\/secrets\//) {
        mount = PROBE2[i]; sub(/\/[^\/]*$/, "", mount); SECRET_MOUNT[mount] = 1
    }
    nextension = split("pem key p12 pfx jks keystore kdbx kubeconfig env", EXT, " ")
    ndispatch = split("cat tac nl less more head tail bat batcat strings xxd od hexdump cut sort uniq base64 wc dd cp mv ln rsync scp tar zip shopt set setopt unsetopt emulate grep egrep fgrep rg ag sed awk gawk mawk nawk busybox jq yq gojq jaq kubectl oc docker podman nerdctl docker-compose gh vault aws az gcloud pulumi cratis printenv export declare typeset env bash sh zsh dash ksh eval", DN, " ")
    ninterp = split(".env|env .env.local|name .env.production|name .envrc|name id_rsa|name id_ed25519|name id_ecdsa|name id_dsa|name .netrc|name .npmrc|name .pgpass|name .pypirc|name .git-credentials|name kubeconfig|name .kube/|path .aws/|path .docker/|path credentials|word credential|word secrets.yaml|name secrets.yml|name /environ|name run/secrets|path .pem|suffix .key|ext .p12|ext .pfx|ext .jks|ext .keystore|ext .kdbx|ext", INTERP_SPEC, " ")
    for (i = 1; i <= ninterp; i++) { split(INTERP_SPEC[i], L, "|"); INTERP[i] = L[1]; INTERP_KIND[i] = L[2] }
    nstem = split(".env .pem .key .p12 .pfx .jks .keystore .kdbx id_rsa id_ed25519 id_ecdsa id_dsa .netrc .npmrc .pgpass .pypirc .git-credentials .kube/ kubeconfig credentials credential secrets.yaml secrets.yml .docker/ /environ run/secrets " stores, STEM, " ")
    # Separate path-only query used by the exemption layer. The baseline command classifier is unchanged.
    if (ENVIRON["GS_EXEMPTION_PATHS"] != "") {
        count = split(ENVIRON["GS_EXEMPTION_PATHS"], paths, "\n")
        ncd = 1; CWD[1] = ENVIRON["GS_CWD"]
        for (i = 1; i <= count; i++) if (paths[i] !~ /^\// || sensitive_path(paths[i]) != "") exit 1
        print "safe"
        exit
    }
    CMD = ENVIRON["GS_COMMAND"]
    for (pass = 1; pass <= 2; pass++) {
        delete queue; delete QUEUE_DIR; delete QUEUE_COUNT; delete QUEUE_LINK; delete QUEUE_LINKS; queued = 0; qi = 0; delete seen; reports = ""
        delete CWD; ncd = 1; nwrap = 0; CWD[1] = ENVIRON["GS_CWD_FALLBACK"]; effective_dir = CWD[1]
        delete LINK_DIR; delete LINK_SEEN; nlink_dir = 0; nlink_wrap = 0
        delete LINK_POSSIBLE; delete LINK_POSSIBLE_SEEN; nlink_possible = 0; link_overflow = 0; link_physical = 0; cdpath_set = CMD ~ /CDPATH=/ || CMD ~ /(export|declare|typeset|readonly|local|read|printf[ \t]+-v)[^;&|\n]*CDPATH/; add_link_possible(CWD[1])
        delete EARLIER_PRELOAD; search_entries = 100000
        nheredoc = 0; hd_shell = 0; hd_interp = 0; INLINE = 0; INLINE_HIT = interpreter_hit(CMD) != ""; commands = 0; complex = 0; simple_ok = 1; TAINT = ""
        enqueue(CMD)
        while (qi < queued) { qi++; tokenize(queue[qi]) }
        if (pass == 1 && bindings > 0) continue
        if (INLINE && INLINE_HIT) {
            report("inline interpreter programs with protected file vocabulary cannot be checked safely", "the read (Claude: Read) tool for an exact non-credential file; use find/ls to locate files first. Never read credential files or disguise the same read in a variable, encoded string or script file")
        } else if (TAINT != "" && (complex || queued != 1 || commands != 1 || !simple_ok)) {
            other_reports = reports; reports = ""
            report("the command names a protected file (" TAINT ") and is not a single literal read", "run the read on its own with literal paths, e.g. cat .env.example; split compound commands into separate calls; do not build the name with variables, globs, loops, pipes, redirections or nested shells; for a commit message or PR body that mentions the name, write the text to a file with the file tool and pass the file")
            reports = reports other_reports
        }
        printf "%s", reports
        break
    }
}
AWK
}

findings="$(run_parser)" || parser_failed
[ -n "$findings" ] || exit 0

# Never reconsider a parser failure or a positive credential finding. Only the baseline's
# ambiguous file/pattern findings can be exempted, with an independent proof of the reads.
exempt_read() {
    local reason paths checked
    [ -n "$command_cwd" ] && [ "$glob_shell_safe" = 1 ] || return 1
    while IFS=$'\t' read -r reason _; do
        case "$reason" in
            'the command names a protected file ('*') and is not a single literal read'|\
            *' has an unresolved file name that may name a protected file'|\
            *' of a glob that may match '*' prints credentials') ;;
            *) return 1 ;;
        esac
    done <<<"$findings"
    paths="$(NODE_OPTIONS='' NODE_PATH='' node "$(dirname "${BASH_SOURCE[0]}")/cratis-guard-secrets-exemptions.mjs" "$command_cwd" <<<"$command_text" 2>/dev/null)" || return 1
    [ -n "$paths" ] || return 1
    checked="$(run_parser "$paths" 2>/dev/null)" || return 1
    [ "$checked" = safe ]
}
if exempt_read; then exit 0; fi

{
    while IFS=$'\t' read -r what alternative; do
        [ -n "$what" ] || continue
        printf 'BLOCKED by cratis-guard-secrets: %s. Use instead: %s.\n' "$what" "$alternative"
    done <<EOF
$findings
EOF
    cat <<'EOF'

rules/general.md: a credential must never enter an agent transcript, and a transcript is saved, summarized and
shared. Ask for the field you need (a jsonpath, custom-columns, -o name, a status field) and say which one;
refer to a secret by name (secret/key, environment variable) in notes, briefs and messages, never by value.

If a value has already appeared in output: stop, do not copy it onward, report "SECURITY INCIDENT" with the
tool-call location and the credential kind, and ask for rotation.

For a false positive, a narrower command naming exact non-credential files is the supported route, not a
workaround: ls the directory first, then use literal file paths (e.g. Specs/given/an_application.cs or
rg -l PATTERN literal-file).

Do not retry the same read disguised behind a variable, glob, wrapper, script file or alias, or work around
the guard. A person who authorized the read sets CRATIS_HOOKS_ALLOW_SECRET_READS=1 in the environment the agent
harness was started from; setting it inside the command has no effect.
EOF
    case "$findings" in
        *"the command names a protected file ("*) printf '%s\n' 'Running the read on its own with literal paths, as suggested above, is the intended retry.' ;;
    esac
} >&2
exit 2
