<!-- cratis-ai-managed: hooks/README.md -->
# Hooks — enforcement, not persuasion

Everything else in `.cratis/ai/` is text an agent may or may not follow. The files here are the part
that runs. They convert the mechanically-checkable Cratis invariants into deterministic checks
that fire whether or not the model remembered the rule.

Three layers:

| Layer | Event | Script | Cost | Effect |
|---|---|---|---|---|
| Pattern pass | `PostToolUse` on a write | `scripts/cratis-pattern-scan.sh` | zero tokens until a match | appends a one-line reminder to context, never blocks |
| Hard block | `PreToolUse` on a write | `scripts/cratis-guard-writes.sh` | zero | exits **2** — the write does not happen |
| Hard block | `PreToolUse` on `Bash` | `scripts/cratis-guard-shell-writes.sh` | zero tokens; one batch Write/Edit classification | exits **2** — a protected reference requires read-only syntax throughout the command; best-effort, not a sandbox |
| Hard block | `PreToolUse` on `Bash` | `scripts/cratis-guard-store-mutations.sh` | zero; parses only commands that mention `cratis` | exits **2** — the store-changing `cratis chronicle` command does not run |
| Hard block | `PreToolUse` on `Bash` | `scripts/cratis-guard-secrets.sh` | zero; parses only commands that mention a credential-bearing tool or file | exits **2** — the guard is a **best-effort, defense-in-depth text filter, NOT a sandbox**: it refuses some harmless commands rather than model the whole shell. Real protection requires **OS-level sandboxing or file permissions**. A command is *tainted* when a protected file-name stem appears in any token, including option values, in any letter case, after quotes, backslashes and line continuations are removed. Only search regex text is exempt: `-e`/`--regexp` values, or the first operand when neither `-e` nor `-f` is present. `-f`/`--file` values and all other operands are paths, not exempt patterns. The stems are `.env`, `.pem`, `.p12`, `.pfx`, `id_rsa`, `id_ed25519`, `id_ecdsa`, `id_dsa`, `.netrc`, `.npmrc`, `.pgpass`, `.pypirc`, `.git-credentials`, `.kube/`, `kubeconfig`, `credentials`, `.docker/`, `/environ` and `run/secrets`. The `.env` stem is a whole-stem rule: a letter or digit right after it releases the word (`Org.DS.EnvironmentalReporting`, `Environments.Specs`, `a.environment.txt`), while `.env`, `.env.local`, `.env_local`, `.env-prod`, `app.env` and `.envrc` stay protected, as do named copies such as `app.env.old`, `prod.env.local` and `app.env~` unless the name ends in `.example`, `.sample`, `.template`, `.dist` or `.defaults`, or in a source, documentation, project, build or markup extension (`.csproj`, `.sln`, `.props`, `.targets`, `.css`, `.html`, `.razor`, `.resx`, `.xaml` and similar); `.json`, `.yaml`, `.xml`, `.config`, `.ini`, `.txt` and extensionless names stay protected. Stars, question marks, bracket expressions and grouped pathname patterns count as the characters they can match when the pattern retains at least two literal stem characters. For `credentials` only, an embedded occurrence in a longer directory component or a recognized source, documentation, project, build or markup filename (for example `Specs/for_ApplicationCredentials/a.cs`, `RecordingCredentials.ts`, `credentials.md` or `Credentials.csproj`) is not a stem hit. Source extensions include `.ts`, `.tsx`, `.js`, `.jsx`, `.mjs`, `.cjs`, `.cs`, `.fs`, `.vb`, `.kt`, `.kts`, `.java`, `.go`, `.ex`, `.exs`, `.py`, `.rb`, `.rs`, `.swift`, `.md` and `.mdx`; the build/markup extensions above also qualify. Only resolved literal path words qualify: variables, command substitution, backticks, unquoted globs and brace expansion never receive the source-filename exemption. Exact `credentials`, non-source `credentials.*` and a `credentials/` component remain protected. Secret-carrier extensions (`.json`, `.yaml`, `.yml`, `.xml`, `.ini`, `.toml`, `.txt`, `.conf`, `.properties`, `.config`) do not qualify; an inner carrier suffix such as `credentials.json.ts` stays protected, as do `secrets.yaml`, `secrets.yml` and their dotted copies. `Credentials.ts.bak` is not source, but remains an allowed literal read and a non-secret path for Git operations. A source destination never releases a secret copy source (`cp credentials.json x.ts`). Other protected patterns, including environment files, private keys and kubeconfigs, retain their classification. Literal path-only `git add`, `git checkout` (including `--ours`/`--theirs`), `git restore`, `git rm`, `git mv`, `git diff`, `git log` and `git show` accept non-secret repository paths regardless of extension or credential vocabulary, including `-- <path>` and `HEAD:<path>`. This exemption applies only to positional operands and uses a strict allowlist, not a Git grammar parser: a plain relative path containing only letters, digits, `.`, `_`, `/` and `-`, or an object operand with exactly one colon in `rev:path`. Tokens beginning with `-` never receive the path exemption; both the original option-looking word and its extracted value are checked for sensitive file patterns. Long attached values (`--option=value`), short attached values (`-Fvalue`, `-ovalue`) and separated values receive the same sensitive-file checks, even when an option-looking token follows `--`; secret values such as `token` or `.env` remain refused. The revision may contain only those same characters with an optional trailing `~N` or `^N` (digits required); the path must satisfy the plain-path rule. Absolute paths, `~`, `..` path components, braces, multiple colons, index-stage syntax, pathspec magic, `--no-index` and unresolved expansions receive no Git exemption and fall through to the conservative checks. Secret-file classification always applies to the allowed path component; unsupported operands retain their original spelling for conservative component and protected-stem checks instead of guessing Git's revision/path boundary. Known source credential directories remain usable only after protected ancestor checks; actual secret-file patterns remain refused even behind these prefixes (`git show :0:id_rsa`, `git diff -- ':(literal).envrc'`, `git show HEAD:.env`, `git diff -- credentials.json`, `git add .env`). Unresolved expansions never receive this Git exemption: `cat Cre$(echo 'dentials.json x').cs`, its backtick variant and `git show HEAD:Cre$(echo dentials.json)` are refused rather than inferred to be source paths. A command is also tainted when an assignment value or any expanded word can contain a stem. A tainted command runs only when it is a single simple command with every word literal: `cat`, `head`, `tail`, `less`, `more`, `wc`, `grep`, `egrep`, `fgrep` or `rg` of paths that are not protected (such as `cat .env.example`); `test` of literal paths; or `cp SOURCE DEST` with no options and a source that is not protected (for example, `cp .env.example example.txt`; the shell-write guard separately refuses `.env` destinations). A single simple `ls` or `stat` may also take glob operands, but not variables, substitutions, wrappers or other shell structure. Tainted searches cannot recurse, search a directory with `rg`, omit `rg` path operands, or use value-taking options other than `-e`/`--regexp`. Every other tainted command is refused, including variables, command substitution, globs for content readers, loops, conditionals, pipes, redirections, here-strings, here-documents, wrappers, `bash -c`, `eval` and transfer tools. Shell-option changes are checked even without a protected stem: modifying `shopt`, `setopt`, `unsetopt` and `emulate` are refused. `extglob` is refused as an option, not merely as text. Shell invocation `-o`/`-O` options, including clustered flags, must name a supported option. Expanded `set` arguments are refused. Only `set` flags `e`, `u`, `x`, `f`, `v`, `E`, `T` and named options `errexit`, `nounset`, `pipefail`, `xtrace`, `verbose`, `noglob`, `errtrace`, `functrace` (including their `+` forms) are supported. The message names the stem: list the directory with `ls`, then name exact non-credential paths, or use `rg -l PATTERN literal-file`. Narrowing to safe literal files is supported remediation, not a workaround; disguising the same secret read behind a variable, glob, wrapper, script or alias remains prohibited. Commands without a stem keep the full analysis. In that analysis a variable can hold any value the command assigns to it anywhere, a positional parameter or an unquoted expansion with glob or space characters is unknown, and an unknown file operand is refused. Residual classes include **shell glob grammar across bash and zsh, option toggles, option arity and quote concatenation**, as well as runtime-generated names, inherited state, filesystem indirection, user-defined commands, external programs and scripts, and searches without a named protected path. These classes are not modeled exhaustively. Use OS-level sandboxing or file permissions, harness isolation and least privilege as the primary boundary. A `jq`, `yq`, `gojq`, `jaq`, `awk`, `gawk`, `mawk`, `nawk` or `busybox awk` command is refused like `env` and `printenv` when any of its words, after quote and backslash removal, holds `env`, `ENV`, `ENVIRON`, `strenv`, `envsubst`, `getenv`, `PROCINFO` or `SYMTAB` as a whole token (so a field named `env` is refused while `environment` and `envelope` are readable); the flag layout is not parsed, and programs read from a file (`jq -f`, `awk -f`) or built from variables are not inspected. Token files and key-extension globs (`*.key`, `*.jks`) are refused only through the listed reader, input, `dd` and transfer commands; see [`secrets.md`](../rules/secrets.md) |
| Hard block | `PreToolUse` on `Bash` | `scripts/cratis-guard-pr-body.sh` | fetches shared rules only for `gh pr create/edit` | exits **2** for inline bodies, invalid notes or conflicting release labels; warns and allows when offline with no cache |
| Cleanup of delivered work | `PostToolUse` on `Bash` (`gh pr merge`, `git pull/merge/worktree`) and `SessionStart` (Pi: `tool_result` and `session_start`) | `scripts/cratis-cleanup-worktrees.sh --hook` | zero when the command is unrelated | never blocks; removes delivered worktrees and branches, reports what it kept |
| Quality gate (Claude) | `Stop` | `scripts/cratis-quality-gate.sh` | one build/test run, only when relevant files changed | exits **2** — the turn does not end |
| Quality gate (Pi) | explicit `cratis_quality_gate` tool | same script | only at a requested verification checkpoint | error on failure; no turn-end hook |
| Handoff checker | not wired: run by the skill | `scripts/cratis-check-handoff.mjs` | local files and git only | errors fail; warnings are advisory unless `--strict` |

### Inline interpreter policy

Inline interpreter argv programs (`node -e`/`--eval`/`-p`/`--print`, Python `-c`, Ruby/Perl/Lua/
osascript `-e`, Perl `-E`, PHP `-r`, Deno `eval`, Bun/tsx/ts-node eval/print, PowerShell
`-Command`/`-c`, and shell `-c` including `-lc`) and executable interpreter heredocs share a
boundary-aware protected-file vocabulary. When a parsed invocation and a vocabulary hit occur anywhere
in the Bash call, the guard refuses the call, even for comments, output strings or aliases of read APIs.
Wrappers and absolute executable paths are recognized; script operands and words merely mentioning an
interpreter are not inline invocations. Python `-m <module>` and Node `--test` are file-running modes,
not inline programs; eval flags and executable heredocs still receive the inline checks. Unknown startup
options fail closed when vocabulary is present.
The vocabulary combines the protected file stems above with `.aws/`, `credentials.json`, `secrets.yaml`
and `secrets.yml`; `credentials` needs word boundaries and `.pem` must not continue into an identifier.
Thus `withCredentials`, `RecordingCredentials` and `.pembroke` are allowed in heredocs, while the bare
word in Python `from google.oauth2 import credentials` is refused. File-shaped key extensions count,
but `Object.keys`, JSON, `process.env.NAME`, bare key properties and `.env.example` are not new triggers.
Existing argv taint refusals remain in force.
Quoted heredoc delimiters disable shell expansion, not interpreter execution. Plain-consumer heredocs
remain data. Use the read (Claude: Read) tool for an exact non-credential file after this refusal; splitting
or disguising the same interpreter read is not remediation. This best-effort text filter is **not a sandbox**:
encoded or split paths, external helper scripts and generated stdin can evade text analysis. OS-level
sandboxing or file permissions are the protection boundary; literal shell reads remain supported.

For false positives, a literal-prefix trailing `*`, including literal directory components, can be
resolved in a known, readable cwd and parent directory. A single reader may stand alone or appear in
an `&&` chain of literal read-only Git metadata commands, optionally after a literal leading `cd`.
The probe is bound to that reader's parsed command index. Arbitrary earlier/later commands, functions,
quoted command names, other separators and shell evaluation do not qualify. Quoted search patterns
and format values remain data. Only fixed code with quoted positional arguments performs expansion;
command text is never evaluated. At most 200 ordinary, non-symlink matches are checked in both physical
absolute and original path contexts. Case-insensitive probing overapproximates filesystem case rules.
Protected matches block even filename-only searches. Unknown cwd, unreadable/missing directories,
complex patterns and ambiguous shell state fail closed. A successful empty expansion of a non-secret
prefix may pass; secret-like patterns (`.env*`, `*.pem`, `*.key`, `id_rsa*`) still block. Empty content
searches with secret/certificate/key-like prefixes also remain blocked. For ripgrep, `-L` follows
symlinks, not filename-only mode. Literal directory checks retain the process-cwd fallback when the
payload omits cwd; glob probing does not. Filesystem check/use races remain: this is not a sandbox.

The Bash write guard checks manifest and environment-file names against both logical and resolved physical basenames; run `cratis ai update` to receive this change.

A Pi session runs guards from its starting checkout (or the bundled corpus when that checkout has none). A command or
file path that targets another checkout is judged by those guards; the bridge never runs the other checkout's scripts,
because a checkout the agent can write cannot be a trust anchor. The guards do read policy data about the write target's
repository for dependency-manifest writes, but only to tighten: the session's policy decides, and a target can block
but never unlock ([Cratis/AI#1256](https://github.com/Cratis/AI/issues/1256); see *Dependency-manifest writes* below). Refresh the corpus in the starting checkout with
`cratis ai update` (scripts are read per call, so no restart), or start a new session in the checkout you change.
Proposed in Cratis/AI#1114 and drafted as `decisions/153-pi-hook-bridge-runs-only-the-starting-checkouts-guards.md`
(status: proposed): do not select the guard corpus per call.

Reader glob probes skip directories only when decoded options establish a nonrecursive reader;
unknown or recursive grep options keep directory matches conservative. Simple sed print/substitution
programs are data only without in-place edits, execution, or file writes; `-f` remains a file operand.
GitHub API endpoints are normalized before checking sensitive paths.
GitHub output filters (`--jq`/`-q`, `--template`/`-t`) may select response fields such as `.env`,
but may not read the process environment through `env` or `$ENV`, including within expressions.
Quoted strings and comments in jq filters remain data. Bundled filter flags are checked too;
`-t` is a title or subject only for `pr`/`issue`/`release` create/edit, `pr merge`, and
`ssh-key`/`gpg-key` add. API endpoint names never opt out of template checks.

The shell-write guard classifies **write-target words**, not every word. It lexes the command into
simple commands. When every command is a reviewed reader or staging verb (`cat`, `head`, `tail`, `wc`,
`ls`, `rg`, `grep`, `echo`, `git status|diff|log|show|add|commit`, `git ls-files`, `jq`, read-only
`awk`, and the like) with no redirect, the words of those commands are not classified, so braces,
brackets and filter text in a read are not refused. Redirect targets, `git commit -F`, `cd` segments and
every word of any command outside the reviewed set are always classified, and a command the lexer
cannot parse (expansions, backticks, parentheses, braces, heredocs, unterminated quotes) falls back to
classifying the whole text, fail-closed. Admissions beyond plain reads, each with its limit:
`jq` takes no value-taking option, so its filter is a plain operand; `awk` is read-only only as
`awk [-F sep] 'program' files` with no `>`, `|`, `@`, `system`, `getline`, `close` or `fflush` in the
program (conservative: `$1 > 5` is refused); a word-leading `*` or `?` glob is accepted only for
`cat`, `head`, `tail`, `wc`, `ls`, `grep`, `egrep`, `fgrep` and `git ls-files`, and a file named like an
option can still change what those print, never what they write; and exactly
`node .cratis/ai/hooks/scripts/cratis-check-pr.mjs` (options `--body-file`, `--label`, `--add-label`,
`--remove-label`, `--pr`, `--base`, `--repo` with a plain value, and `--strict`) and
`bash .cratis/ai/hooks/scripts/cratis-cleanup-worktrees.sh` (`--dry-run`, `--quiet`, `--no-fetch`) may
run: the path must match as one literal word (no `./`, `..`, absolute, variable or glob spelling), nothing
is admitted after a `cd`, and writes to those files stay refused. The working directory decides which
copy runs. A write-target word with expansion syntax (`$`, backtick, `~`, parentheses or braces) is judged by every
suffix that follows a slash in it (`$PWD/.cratis/x` and `~+/.cratis/x` are treated as `.cratis/x` in the working
directory), without parsing the expansion, and refused if a suffix is protected, which includes a read of a protected path through a variable. This is a
best-effort lexical check, not enforcement: a variable holding the whole path still passes for ordinary commands.
A separate destructive-operand scan refuses removal, move sources, `find -delete` and `git clean` operands
that reach protected controls or their ancestors. Literal cwd changes are resolved:
`cd node_modules && rm -rf .` is allowed when that directory contains no controls; an uncertain cwd or
unresolved destructive operand is refused only after a destructive operation is identified.

Command positions are exposed only by assignments and these established execution prefixes:
`sudo`, `doas`, `env`, `command`, `builtin`, `exec`, `nohup`, `nice`, `ionice`, `timeout`, `time`,
`stdbuf`, `xargs`, `setsid`, `chroot`, `nsenter`, and `busybox`. The scan also handles `eval`, literal
`sh`/`bash`/`dash`/`zsh`/`ksh`/`ash` scripts (`-c`, including option arguments), `find` actions
(`-exec`, `-execdir`, `-ok`, `-okdir`, `-delete`), and Git global options before `clean` (including
value-taking `--attr-source`, `--config-env`, and legacy `--super-prefix`). `env -S`/`--split-string`
values are split into argv (whitespace, quotes and supported escapes), never parsed as shell source;
argument punctuation remains data. Unsupported split-string shapes use the uncertainty rule below.
Every wrapper uses the same argv dispatch, retaining the original command's redirections, heredoc
bodies and inherited pipeline input through nested prefixes and split strings. Destructive `xargs`
executions have unresolved stdin operands even with replacement strings or safe literal operands.
Literal shell stdin from here-strings, heredocs, and `echo`, simple `printf`, or `cat` pipelines is
inspected, including shells selecting `-`, `/dev/stdin`, `/dev/fd/0`, or `/proc/self/fd/0`. Input
redirections are applied in order: fd-0 aliases retain inherited data, `/dev/null` or other opaque
files replace it, and nonzero input descriptors do not replace stdin. Arbitrary file contents are not read.
Only stdout that still feeds the pipeline is propagated; `|&` is a pipe operator with a conservative
merged-descriptor route. Effective non-interactive `-n`/`-o noexec` scripts are not executed. Calling-shell substitutions are still inspected, including for syntax-only
shells. Ordinary reader data, comments, and properly terminated non-executed heredoc bodies remain data.
Arithmetic shifts are not heredoc redirections. Unquoted heredoc substitutions are checked accordingly.

An unclassified execution boundary uses one uncertainty rule: refuse when its remaining executable text
contains destructive-verb, Git-clean, or find-delete evidence; otherwise allow. This includes nesting
beyond four recursive script levels, unterminated or ambiguous heredocs/arithmetic, and unknown option
value shapes. Known heredoc bodies are removed from the depth fallback unless selected as shell stdin.

This guard is cooperative, not a sandbox. Arbitrary wrappers, script files, interpreter programs, and
unknown-program arguments are not inspected; for example, `unknown-program rm -rf .` is allowed.
Expansion-produced verbs (`r=rm; $r -rf .`), dynamic stdin scripts,
filesystem changes earlier in the command (including newly created symlinks), and `CDPATH`
effects remain limitations. Tools outside the destructive verb set (such as `rsync --delete`,
`tar --remove-files`, `zip -m`, and interpreter one-liners) are not covered. No command text is executed
by the guard. The separate existing reference/readonly and secrets checks still apply.
Run `cratis ai update` to receive this protection.

Git reflog selectors with unprotected prefixes (`stash@{0}`, `HEAD@{1}`, `branch@{upstream}`) are revisions, not paths.

The shell-write reference scan keeps conservative leading-dot intersections: a tool named `Bash`,
`SHELL`, and the hook process's options do not establish the execution shell's options. Globbed writes
therefore remain blocked. Read operands under protected paths are not write targets: `rg -n`/`-l`,
quoted `--glob`/`-g` filters, `grep`/`egrep`/`fgrep` filename filters (`--include`/`--exclude` with a non-empty
`=value` or separate literal value, never an unquoted glob), and numeric/last-line `sed -n …p` scripts are recognized as read-only.
Plain `git branch --list` and `git tag -l`/`--list` accept literal pattern operands, including quoted globs;
option-looking operands, mutation flags and extra options are not admitted. These list forms retain the
`&&`-only chain restriction. `git branch -l` is not a list exemption.
Reference extraction discards only the non-value-bearing match text of simple `${NAME%pattern}`,
`${NAME%%pattern}`, `${NAME#pattern}`, `${NAME##pattern}`, case-conversion operators (`^`, `^^`, `,`, `,,`),
and numeric offset/length forms. An opaque placeholder preserves the expansion marker and unknown path-prefix
and segment views of a plain parameter; an additional empty-value view retains adjacent literal spellings.
This is not shell evaluation: nested, malformed, default/assignment, replacement and command-substitution
bodies remain visible, and the command lexer still rejects expansions. Literal or decoded placeholder
collisions disable the rewrite.

`cp`, `rsync` and `install` have a separate, closed destination grammar. Reviewed options must precede
operands; unknown/abbreviated options, options after operands, remote rsync destinations, directory changes
and input redirects fall back to whole-command classification. Explicit destinations, redirects, and
implicit directory/basename write targets remain classified by the Write/Edit guard. Directory destinations
include `-t`, trailing slashes, existing directories and multiple-source copies; uncertain destinations are
checked as both files and directories. `-T` selects a file destination. Existing file destinations permit
renames. Protected source paths themselves are reads (the secrets guard still applies); for example,
`cp .mcp.json /tmp/backup.json` is admitted, but `cp .env .` is not. Source globs may copy to literal external
directories such as `cp Source/Foo/*.md /tmp/cratis-out/`. Their real matched basenames are still classified:
protected environment names remain writes even outside repositories. Missing or uncertain matches retain
conservative glob classification. Inside repositories, possibly protected implicit
glob basenames and rsync directory contents fail closed; leading wildcard basenames conservatively include
dotfiles. Globs that can supply option-shaped source filenames are not admitted. No copy command is executed
by the check; only literal path metadata is queried.
`sed -n` scripts with writes, execution or extra options are not exempt. `cd` permits `&&`
read/search chains, including pipelines of reviewed readers, but never a piped `cd` or index-changing
command. `git branch --show-current` retains the `&&`-only restriction; semicolons and other
separators remain refused for these cwd/branch forms. Any file redirection in a cwd-changing chain fails closed because
its target is not proven against the changed cwd. Mutating commands and protected redirects stay
blocked. No shell-option assumption is used to dismiss leading-dot intersections.
Heredoc bodies receive the same conservative whole-text reference scan as other command text,
including code-like braces. Interpreter syntax does not exempt embedded shell strings. If an inline
script is blocked, write it with the edit/write tool and run the script file instead.
Portable bracket classes are kept; ambiguous backslash-bearing classes are widened instead of passed
as invalid awk regexes.

**Allowlisted safe shapes (Cratis/AI#1076, #1153).** A command naming a protected file is admitted only when
it matches one of these shapes; everything else is refused. Each shape has sibling allow and refuse specs.

| Shape | Admitted | Still refused |
| --- | --- | --- |
| Source file whose name only contains a credential word (`RecordingCredentials.ts`) for `git add`, `diff`, `checkout`, `restore`, `rm`, `mv` | Files are classified by real secret patterns (whole file stems such as the env file family, key and certificate extensions, cloud and cluster config files), not by substring | Every real secret pattern in any case or subfolder, and index-stage forms (`:2:`, `:3:`) of them |
| Leading `NAME=value` before another allowlisted shape | A plain value on a name that does not change how programs load or resolve | Loader, path, shell, git and tool-config names, values naming a protected file, expansions |
| Quoted message, title or body of `git commit` and `gh pr\|issue create\|edit\|comment` | Literal quoted text is data | File-valued options (`-F`, `--file`, `--body-file`), substitutions, trailing positional paths |
| Here-document body | Quoted delimiter body, or an unquoted body without substitutions, fed to a plain consumer | Substitutions in an unquoted body, any body fed to an interpreter or shell (permanent: write a script file with the edit tool instead) |

A symbolic link, or a path below a linked directory, is followed through the working directory (bounded hops);
a chain that ends at a protected name, loops or cannot be followed is refused, so a source-looking link name
gives no exemption.

Literal `git ls-files` pathspecs are filename metadata, including `-s`/`--stage` and `--debug`,
so credential-worded source directories do not taint that single command. Literal non-verbose
`git status`, summary-only `git diff --stat`/`--numstat`/`--shortstat`/`--name-only`/`--name-status`,
and non-interactive `git add` of proven directories also permit secret-like source folder names.
Verbose status, patch diffs and interactive staging receive no such exemption. Credential content
reads, including `credentials.json` inside source folders, remain refused. Bare `git grep` uses grep's pattern/file distinction, including `-e`
pattern values; protected pathspecs remain blocked. `git show` and `git cat-file` of secret paths
remain content reads, not filename metadata.

Consumers receive these hook changes by running `cratis ai update`.

The Claude Code wiring that fires them is tracked here, in
[`settings.template.json`](./settings.template.json). Claude reads `.claude/settings.json`. In a
repository set up with `cratis ai install`, that file is a **symlink** to this template and follows
every `cratis ai update`; there is nothing to copy. The template runs each script through `bash`, so
a checkout or install that lost the scripts' execute bit still enforces every guard. Where the corpus
is present without the CLI,
activate the hooks by copying the template once:

```bash
cp .cratis/ai/hooks/settings.template.json .claude/settings.json
```

If you already have a `.claude/settings.json` of your own, merge the template's `hooks` block into it
rather than overwriting — the rest of that file is yours — and re-copy after the template changes.
**Edit the template, never the copy or the managed file**: `.cratis/ai/` is the source of truth (see the
[corpus README](../README.md)), and `cratis ai status` reports a hand-edited managed file as drift.

The markdown files in this folder (`agent-stop.md`, `pre-commit.md`) remain *lifecycle guidance* —
they describe what a hook should do for tools that have no wiring yet.

> Hooks use native wiring rather than a shared folder adapter: Claude Code reads `.claude/settings.json`;
> Codex has a shell-only adapter described below. The Pi harness bridges the same scripts to its own events through the `cratis-hooks`
> extension under `../harnesses/pi/extensions/` (its `bash` tool feeds the store-mutation, secrets, shell-write and PR-body guards, its
> `write` and `edit` tools the write guard); Copilot would read `.github/hooks/*.json`, and no
> Copilot wiring ships yet.
>
> In Pi the quality gate is not run at the end of a turn. Pi waits for end-of-turn handlers before it
> starts the next prompt, so a gate run there froze the session for as long as the build and tests took.
> Instead the bridge registers a `cratis_quality_gate` tool that runs the same script in the foreground:
> it shows which gate is running, Escape cancels it, and it stops after
> `CRATIS_HOOKS_GATE_TIMEOUT_SECONDS` (default 300 seconds, capped at 600), including planning and working-tree checks.
> A timeout or a cancellation is reported as an error that says nothing was verified, never as a pass.
> An inherited dry-run setting cannot produce a verified result, and a passing gate checks that the
> working tree stayed unchanged in the content it can observe during the run. Pi does **not** invoke or request this tool
> at the end of each prompt: an edit or a read-only turn is not task completion. Run affected-project
> checks while iterating, and run the full CI-equivalent gates before claiming completion or
> pushing/opening a PR (Tier 1/2 where required). The explicit tool selects gates from **all** current
> working-tree changes, not just the last turn, and does not replace the repository's full CI matrix.
> The gate never runs in the background, where it would race the agent's next edits.

Tracked-file stability follows Git-visible contents, not byte-exact disk contents: lossy clean/EOL
conversion and Git's assume-unchanged or skip-worktree settings can hide raw disk changes. If you
use those settings, independently verify raw file contents or remove the hiding settings before
relying on this check.

## Codex shell-command adapter (partial)

[`../harnesses/codex/hooks.json`](../harnesses/codex/hooks.json) registers one native
`PreToolUse` command running `hooks.mjs` for `^Bash$`. Per the
[Codex hook contract](https://developers.openai.com/codex/hooks/), shell calls and unified
`exec_command` calls are normalized to `tool_name: "Bash"`, with shell text in
`tool_input.command`. The adapter requires that canonical payload, an absolute existing
`cwd`, a nonempty `session_id`, and `hook_event_name: "PreToolUse"`. It does not match
raw `exec_command` or invent tool aliases. `write_stdin` input to an already-running
session does not trigger another `PreToolUse` check.

The authoring setup (`yarn workspace @cratis/harness-setup run setup`) links
`.codex/hooks.json` to the corpus asset, repairs owned stale links, and refuses occupied
parents or user-owned hook files, even with `--force`. It leaves other Codex configuration
alone. **Consumer activation through `cratis ai install/update` is not delivered by this
adapter**: the CLI's Codex installation plan needs a separate change. Authoring setup
and isolated fixtures are not evidence of installed or end-to-end Codex runtime coverage.

The bridge runs the store-mutation, secrets, PR-body and shell-write guards through
Bash, using the payload's working directory and inherited environment. It never executes
the pending command. A denial is final; the later guard cannot override it. Malformed
input, a missing managed guard, spawn failure, signal, unexpected nonzero exit, malformed
JSON output, excessive output, or an internal deadline produces explicit denial JSON and
exit **2**, not synthetic success. Child warnings are retained as model-visible context;
child allow/rewrite decisions are not forwarded. Input is limited to 1 MiB and two seconds;
each child has ten seconds plus bounded process-group termination/reaping, shorter than
the native thirty-second hook deadline. Cleanup targets only the detached child process
group on macOS/Linux; processes deliberately escaping that group are not contained.

This is a guardrail, **not absolute enforcement**. Node, Bash and Git are required to
launch the adapter; native callback failure, crash, timeout, or malformed-response behavior
can fail open before a supported denial is received. Other local hook configurations and
specialized tool paths are outside this adapter's control. The existing scripts retain
their own deliberate allowances and limits: missing `jq` makes the store, secret and write guards refuse every call;
the quality gate blocks changed trees (dry runs warn only), and pattern scanning warns once per session without blocking.
PR checks can allow with an unchecked/offline warning; command-text parsing cannot see all indirect
execution. Inherited `CRATIS_HOOKS_ALLOW_STORE_MUTATIONS=1` and existing script configuration
are preserved. An adapter exit **0** is not proof that every underlying check ran.

**Not wired:** `apply_patch`/file-write protection (a patch is not a single-file write),
pattern scans, an explicit quality-gate tool, Stop gates, SessionStart, SessionEnd,
and automatic worktree cleanup. Use the repository's explicit verification and cleanup
workflows; this slice neither provides full hook parity nor completes Codex integration.

## Cleanup of delivered work

`scripts/cratis-cleanup-worktrees.sh` is the one place that removes linked worktrees and local
branches after their work shipped; worktrees pile up otherwise (`gh pr merge --delete-branch`
cannot delete a branch that a worktree still has checked out, so the pair is left behind) and eat disk.
It removes only on **evidence of delivery**, never on a guess: the tip is merged into `origin/<default>`
and was integrated rather than merely sitting on the default branch's first-parent history (where a
brand-new empty branch sits), or it is merged and its upstream is gone, or GitHub reports a merged pull
request whose head is exactly that tip. It never forces: a dirty, locked, current or live-held worktree
is kept, as is anything undelivered, and every kept item is reported with its reason. Before removal
(including dry-run), it checks for live processes with a cwd or open file under the worktree, preferring
validated `pi-holders --json` results with `jq`, falling back to `lsof` when either is unavailable.
The fallback takes one process-wide name listing per candidate, not inode-based `lsof +D`, with up
to three attempts on errors/incomplete results. Unrelated absolute-path FD-info diagnostics are
ignored; unresolved errors, incomplete target names, unknown paths and shared-inode ambiguity keep
the worktree. Only the script and its descendants are excluded; ancestors, including a parent shell
or agent session with cwd in another worktree, still count. Missing tools keep it. Git status is
rechecked after the holder check, immediately before removal. Ignored/untracked files
(`node_modules`, build output, `.env`, local databases, `.ai-work/`) also keep it: archive or remove them
first. Non-empty `.ai-work/` directories, even when tracked, are additionally kept as
"has work records (.ai-work/)" by default.

- **When it runs.** After a Bash command that delivers or integrates work, and at the start of every
  session, so orphans left by any earlier session, crash or harness are collected too.
  Claude Code and Pi are wired (`settings.template.json`, the `cratis-hooks` Pi extension).
  Harnesses with no hook wiring (Copilot, Cursor, OpenCode) rely on the **ship-changes** prompt, whose
  final step runs the same script, and on running it by hand.
- **By hand.** `bash .cratis/ai/hooks/scripts/cratis-cleanup-worktrees.sh [--dry-run]` from any worktree;
  run from the main checkout to also collect the worktree you are standing in. Add
  `--include-work-records=<path>` only after preserving any records you still need. It bypasses the
  record-preservation check for that exact worktree only (repeat for multiple paths), permitting clean
  tracked `.ai-work/` content to go with it, never ignored/untracked files. Bare `--include-work-records`
  exits 2 with guidance. It never overrides locks, live holders or other safety checks. Hook mode
  ignores scoped opt-ins; automatic hooks never opt in.
- **GitHub lookups.** The complete worktree and branch sweep is planned before any removal. Git
  ancestry is checked first; only a plan needing more evidence triggers the single REST batch. It
  reads the latest 100 closed pull requests, so older merged branches absent from that page are simply
  kept. Only merged entries with the exact branch and head commit qualify. Hook runs share an atomic
  stamp and cache under the Git common directory, with at most one request per repository every
  15 minutes, including failed attempts. A fresh successful cache is reused. A failed request, invalid
  response, or unavailable lock without a fresh successful cache aborts **all** removals in that sweep,
  including ancestry-proven worktrees and branches, with a one-line notice. Failed attempts are marked
  for the full window: later plans needing GitHub also abort all removals without retrying, while plans
  needing only ancestry evidence proceed without GitHub. Locks older than 15 minutes can be reclaimed.
  Manual runs are not throttled, but also use at most one request per run and abort all removals if
  that request fails.
- **Disable GitHub only.** Set `CRATIS_CLEANUP_NO_GH=1` to avoid all GitHub lookups while keeping
  cleanup based on Git ancestry enabled. Missing `gh` or `jq`, a non-GitHub origin, or an invalid
  repository slug also select ancestry-only cleanup before planning: unproven items are kept, with
  no GitHub call, abort, or failed-attempt marker.
- **Pin a long-lived worktree.** Use `git worktree lock <path>` to keep it out of cleanup; release the
  pin with `git worktree unlock <path>` when ready.
- **Self-test.** `--self-test` plants delivered, dirty, unmerged, brand-new, work-record and locked cases
  (including detached locks), checks manual opt-in and hook protection, and fails if any is handled wrongly.
- **Opt out.** `CRATIS_HOOKS_SKIP_CLEANUP=1`.

## What is enforced

Rule numbers refer to the numbered list in [`../rules/general.md`](../rules/general.md).

**Blocked outright** (`PreToolUse`, exit 2):

- `package.json`, `Directory.Packages.props`, `global.json`, `NuGet.config` (also `NuGet.Config` and `nuget.config`),
  `yarn.lock`, `package-lock.json`, `pnpm-lock.yaml`, `packages.lock.json` — unless the
  repository's dependency-manifest policy allows them (see below)
- `.env`, `.env.*`, `*.env` — secrets
- Agent controls: `.claude/settings.json`, `.claude/settings.local.json`, `.mcp.json`,
  `.pi/settings.json`, `.pi/extensions/**`, `.cratis/ai.manifest.json` and `.cratis/ai.json`
- The installed `.cratis/ai/**` corpus, including when its manifest is missing or unreadable.
  Adapter paths in `.claude/**` and `.pi/**` are protected according to the manifest's
  `Integrations` entries. Both addressed paths and symlink destinations are checked, including
  the Claude settings link to the hook template. Without an installation manifest, authored
  corpus and harness adapters remain editable only when Git `HEAD` records the authoring layout:
  `Cratis.AI.slnx`, the guard source and the `@cratis/pi` package in `Source/Pi.Plugin`. Changing a
  remote URL or adding uncommitted files does not establish this source-repository exception.
  The two policy JSON files remain protected in the source repository.

For agent controls, report the intended change rather than rewriting permissions or hooks.
A person edits settings; `cratis ai update` replaces managed files using the CLI's filesystem
operations, not agent Write/Edit calls. Before reference classification, the shell guard admits
only these standalone install/repair operations (Node must be available):

- Literal `cratis ai init`, `cratis ai update` or `cratis ai restore`, optionally followed only by
  `--force` or `--dry-run`. Other arguments receive no exception. This invokes the CLI rather than
  granting file-content writes.
- `ln -s`, `ln -sf` or `ln -sfn` with exactly a target and a link. The link must be below `.pi/`,
  `.claude/`, `.cursor/`, `.opencode/` or `.github/` in the current repository. Resolve the target
  relative to the link's directory: both its lexical path and its physical path (existing ancestors
  resolved, including symlinks) must stay inside that repository's `.cratis/ai/`. The link's parent
  must physically stay in its managed folder. A present `.cratis/ai.manifest.json` must contain an
  exact `Integrations` link entry (`Path` and a string `Target`); missing/invalid entries or invalid
  JSON refuse the repair. A missing manifest also refuses every link repair, even if the corpus
  tree already exists; use the standalone installer commands instead. Both addressed and physical
  link names are checked against the write guard's own `control_patterns`, read without executing
  that guard. Hook, agent, guard, extension and workflow trees cannot be repaired with `ln`, even
  when a manifest lists the link. Recognized repairs that fail validation are blocked outright,
  rather than falling back to an uninstalled repository's more permissive reference policy.
  Only links whose lexical or physical target lands in the corpus enter these repair checks.
  Ordinary non-corpus links and calls outside Git retain the original reference policy; a
  symlinked link parent or target alias cannot disguise a physical corpus target.
- These exceptions accept simple whole-word quoting, but no `cd` prefix, chaining, pipes,
  redirects, substitutions, expansions, escapes, comments, globs or multiline shell constructs.
  Existing directories cannot be replaced; an existing symlink to a directory requires `-sfn`
  so `ln` cannot follow it and write into its target. File Write/Edit calls, including writes
  through repaired links, remain protected as before.

Before the reference fallback, destructive and bulk operations are checked by their effective
scope against the shared write policy. This includes removal/movement, find-delete, Git clean,
recursive copy destinations, local rsync destinations, archive extraction (including an implicit
current directory), explicit Git path rewrites and whole-worktree content effects. Literal `cd`
and Git `-C` contexts are tracked. Tar aliases, ditto, pax, cpio, 7-Zip extraction and Git
read-tree/checkout-index content effects use the same destination policy. Classified families
require exact recognized options, including their argument arities, before any dry-run, listing
or index-only allowance; option abbreviation and unknown options are refused. Git pathspec magic
is conservatively scoped to the enclosing worktree. Unknown destinations and uncertain execution
contexts refuse rather than assume a clean scope. Ordinary single-file copies are not treated
as recursive extraction.

Archive extraction is refused regardless of destination or current directory; exactly recognised
list/test/stdout modes remain admitted. Creation/append is an ordinary write of the archive output
path (or stdout) only with exactly recognised non-executing, non-deleting options; unknown options,
source deletion and program execution are refused. Option environments (`UNZIP`, `UNZIPOPT`,
`TAR_OPTIONS`, `ZIPOPT`) and argfile arguments are refused; assigning/exporting those variables is
also blocked. Extraction-to-stdout forms do not accept `--`. Extract outside the agent shell (or ask
the user), then copy the specific files needed.

Archive operands (tar/bsdtar/gtar, zip, 7z, jar, ar, cpio, pax; ditto and unar are already refused outright)
must not be able to expand into an option or an `@listfile` reference. A word containing an active glob
(`*`, `?`, `[`) is admitted only when its **first** character is a literal character other than `-` or `@`: a plain
character, a character of a plain quoted segment, or a backslash-escaped plain character. A leading glob, a
`$` expansion, a backquote or a `$'..'`/`$".."` segment never anchors, quoted or not (`"$x"?`, `"$PWD"/?x`). The
same rule applies in an option-value position (`-f ""?`). In archive mode any word containing a `$'..'` segment
with a backslash is refused whether or not it has a glob, because its escapes are not decoded. This is a lexical
check: it never expands the glob, reads the directory or runs anything, so it does not depend on which files
exist today. **Compatibility change:** `tar -cf out.tar ?x`, `zip out.zip [a]*` and similar unanchored patterns are
now refused even in a directory with no option-shaped names. Re-spell them with a literal anchor (`./?x`,
`dir/?x`), which stays allowed. `--` is not an anchor for any family (tar, zip, 7z, cpio, pax, ...): the guard
cannot verify what each tool does after it, so the remediation is `./`. A `--` that is itself an option value
(`zip out.zip -x -- ?x`) is data, not a terminator. Git checkout-index still requires a directory
prefix ending in `/`, checked against all protected-path policy.

In destructive scope only, an existing directory also receives a metadata-only inventory for
environment-named descendants using the write guard's environment patterns. Matching entry names
include files, directories and symlinks, case-insensitively. Nested symlinks are not followed;
addressed directory aliases still receive the ordinary physical-path checks. Inventories are
bounded to 250,000 entries and five seconds per hook call, deduplicated within that call, never
cached across calls. Environment patterns cover control characters in entry names. Undecodable
names, inspection errors, changes observed during inspection, missing Node and exhausted limits refuse. Clean ordinary directories (including dependency/build trees) and
missing operands remain usable. Normal references and Write/Edit do not inventory descendants.

Git restore is index-only only when a narrowly parsed `--staged` form has no worktree flag.
Narrowly parsed default/soft/mixed reset also remains an index-only operation.
Checkout path forms and restore paths use their explicit scope; reset hard/merge/keep, stash
content operations and forced/discard/merge branch changes use whole-worktree scope even from
subdirectories. Ordinary non-forced branch checkout/switch/creation remains allowed intentionally;
this is not protection from every Git branch transition, alias, hook or configuration effect.
Unresolved Git worktree selection is refused for content effects.

All commands retain the later reference policy. The shell-write guard scans the **whole command text**
for protected references, including nested strings, heredoc bodies and option values. It
removes simple quoting/escapes, checks case-insensitive spellings, and asks the write guard's
`--references` batch mode to classify candidate paths relative to the hook cwd. Original
spellings are retained too for physical-path checks on case-sensitive filesystems. The lowercase alias of a path is dropped only where the original path exists and its
lowercase spelling provably does not (a case-sensitive lookup); any doubt keeps it. Glob/bracket patterns are checked against that same policy; brace patterns
are conservative. A directory containing owned controls/managed paths also counts, such as
`.claude`, `.pi/extensions` or installed `.cratis/ai`; no second tree list lives in the shell
guard. Other trees, including `.github/workflows`, count only if the write policy protects them.
Dependency manifests, including `package.json`, retain their origin/opt-in allowances.

**No protected reference: allow.** For example, `npm test`, `dotnet build`, `bash --version`,
`bash --help` and `cd src && echo ok > out.txt` are unaffected. If any reference exists,
**every simple command must be on this read-only allowlist**:

Only the following **exact options** are exempt, because they select/present reads rather
than create files or name helpers. Repository configuration can still run helpers for
allowed Git verbs. Any other option denies, including long-option
abbreviations and unlisted `--option=value` forms. `--` ends option checking; remaining
arguments are operands. A lone `-` is a stdin operand. Value-free short flags may combine
(e.g. `grep -ni`); value-taking forms must use the explicitly listed spelling.

| Command | Permitted options |
| --- | --- |
| `cat` | `-n -A -v -e -t -s -b` |
| `head`, `tail` | `-n N`, `-nN`, `-c N`, `-N` (numeric counts); no `-f` |
| `wc` | `-l -w -c -m` |
| `ls` | `-l -a -A -1 -h -d -R -t -r -F` |
| `df` | `-h` |
| `rg` | `-n -l -i`, `--files`; literal `--glob`/`-g` filters; with an explicit `--no-config` option only: `-A N -B N -C N -m N` (digits), `-t NAME -T NAME` (alphanumeric), `-S -o -s -I -N` (also in short-flag groups). No `--hidden`, `--no-ignore` or `--iglob` |
| `grep`, `egrep`, `fgrep` | `-n -i -r -R -l -L -c -v -w -x -F -E -H -h -o -q -s`; `-e PATTERN`, `-A N`, `-B N`, `-C N`; `--include=PATTERN`, `--exclude=PATTERN` or a separate literal pattern value; a search pattern is still required |
| `echo` | `-n -e -E` |
| `printf`, `test`, `[`, `true`, `false`, `pwd` | None (in particular, no `printf -v`) |
| `git status` | `-s -b --short --porcelain` |
| `git diff` | `--stat --numstat --name-only --name-status --cached --staged --check -p -U<N> --no-color`; extra presentation flags remain refused (see #1255 below) |
| `git log` | `--oneline --stat --name-only -n N -nN -<N> -p --no-color --format=<fmt> --pretty=<fmt> --follow` |
| `git show` | `--stat --name-only -p --no-color --format=<fmt>` |
| `git add` | `-A -u -p -v --all`; literal named paths, including corpus files, and path globs for installed prompts. No `-f` or `-N`/`--intent-to-add` |
| `git restore` (index only) | `--staged`/`-S` required, optional literal `--source`/`-s`; no worktree, patch or file-input option; literal repeated `-C` is supported |
| `git reset` (index only) | Default, `--soft` or `--mixed`; `--no-refresh -q --quiet`; no content-mode, patch or file-input option |
| `git commit` | `-m MSG`, `--message MSG`, `-mMSG`, `-a`, `-q`; `-F FILE` only for a literal non-protected file; no `--no-verify` |
| `git blame`, `ls-files`, `rev-parse`, `check-ignore`, `grep` | None |
| `git branch` | Exactly `--show-current`, or `--list` followed only by literal patterns |
| `git tag` | `-l` or `--list`, followed only by literal patterns |
| `cp` | `-r -R -p -a -f -v -n -i -u -T -L -P -H`; `--recursive --force --verbose --no-clobber --archive --no-target-directory`; `-t DIR`, `-tDIR`, `--target-directory DIR`, `--target-directory=DIR` (also in short-flag groups) |
| `rsync` | `-a -r -v -n -u -z -t -p`; `--archive --recursive --verbose --dry-run --update --compress --times --perms` |
| `install` | `-c -v -C -p`; `-d` directory operands; `-m MODE`/`-mMODE` (three or four octal digits); the same target-directory forms as `cp` |

### Support matrix and boundary (#1252, #1223)

These guards check a **supported command-shape subset on a best-effort basis**; they are defense in depth,
not a sandbox. File permissions and OS-level isolation are the boundary. "Out of scope" below means the guard
does not examine the shape, **not** that the shape is safe: a zero verdict there proves only the limit.
Standalone verdicts differ: the secrets guard decides reads, the shell-write guard decides writes and
destructive scope, and an allowance by one never authorizes the other. A support-matrix spec in the
Cratis AI repository pins each row with JSON-only invocations (no candidate text is executed).

| Class | Supported | Refused | Out of scope (not examined) |
|---|---|---|---|
| State inherited from earlier calls | The supplied `cwd`; literal `cd`/`git -C` within one command; modeled archive option environments | Unresolved destructive destinations; `UNZIP`/`TAR_OPTIONS`-style archive environments | Earlier assignments, executor shell options (`dotglob`, `nullglob`), files created by prior calls or races |
| Aliases and functions | Literal executable names | Protected references and unresolved destructive effects stay visible | What an alias, function or shadowing executable does; definitions are never loaded or run |
| Directory resolution | Literal cwd, `cd`, Git `-C`, logical and physical (symlink) path checks | Ambiguous destructive cwd; links resolving into protected or whole-worktree scope | `CDPATH`, unmodeled directory options, symlinks created during execution |
| Expansion and quoting | Literal and quoted operands; ordinary source globs and bounded literal-prefix probes; archive operands whose first character is a literal other than `-`/`@` (`./?x`, `dir/?x`; a quoted expansion such as `"$x"` never anchors, and `--` is no anchor) or quoting | Archive operands that can expand to options or `@` (above); unresolved destructive operands; over-budget parsing | General shell grammar (bash versus zsh), indirect expansion |
| Wrappers and shell entry points | Modeled wrappers (`env`, `nice`, `sudo`, `timeout`, …) and literal nested `sh -c` bodies | Protected inline-interpreter vocabulary; executable heredocs; uncertain destructive wrapper context | Dynamic code, external scripts, generated stdin, custom wrappers, archive file-list (`-T`) contents |

Remaining redesign (a command-shape allowlist per tool family, argument-file and dynamic-code handling, a
recovered #1222 shape inventory) stays on #1223. Shipped hook changes reach a consuming repository through
`cratis ai update`.

### Read-only admissions and deliberate refusals (#1255)

| Case | Decision | Reason | Workaround |
| --- | --- | --- | --- |
| 1: extra `git diff` flags | Refused, unchanged | Any `git diff`, including the forms already accepted, can run `diff.external`, `.gitattributes` textconv or the pager, and these flags do not prevent that (reproduced with `-w` and `--shortstat -p`). Keeping them refused limits what is newly accepted; it does not remove that risk. Re-admission needs guard-enforced sanitized configuration, tracked separately. | Use the existing exact option list above. |
| 1: extra `rg` flags | Narrow admission | Only the numeric context/count, alphanumeric type and short display flags listed above qualify, and only with an actual `--no-config` option disabling environment-selected configuration. A value or operand spelling `--no-config` does not qualify. Hidden/ignored-file expansion and all other new options stay refused. | Add `--no-config`, for example `rg --no-config -n -C 2 'a]*b' .cratis`. |
| 2: corpus script execution | Named allowlist, unchanged | The two exact entries below are already accepted; other scripts and `cd X && node …` remain refused because a script or another checkout's copy can write protected paths. | Run the exact named invocation from the current checkout without a `cd` prefix. |
| 3: scratch heredoc mentioning a protected path | Refused, unchanged | The whole command includes its body even when the destination is unprotected; that file could later be executed or sourced. Quoted/unquoted delimiters and append redirects are not exemptions. Stdout-only `cat <<'EOF'` remains accepted. | Use the Write tool for scratch files containing protected text. |
| 4: glob-like searches and file/test filters | Quoted search patterns and `ls -d Arc*` already accepted; wildcard test filter refused | `rg 'a]*b' .cratis` and `rg -n '^[a-z-]*' Source` (also with `\| sort`) treat the quoted pattern as data; path operands stay checked. `Foo*` can intersect `*.env`, and `dotnet test` compiles, executes code and writes bin/obj: it is not a read-only verb when a protected reference exists. | Use `dotnet test --filter 'FullyQualifiedName~Foo'` or `--filter 'ClassName=…'`; `~` is already a contains-match. With no protected reference the ordinary policy allows it, not a dotnet exemption. |
| 5: `git add` a named corpus file | Accepted, unchanged | Staging changes the index, not the working-tree content. The Write/Edit guard still protects that content. Chained content writes, `-f`, `-N`, status-variable and push chains remain refused. | Use `git add -- .cratis/ai/skills/s/SKILL.md` with the exact allowed options. |

These options were refused before #1255. This is a closed allowlist, not an admission
of arbitrary presentation options: `--pre`, `-f`, `--hostname-bin`, `--type-add`, `-z`,
unknown options and invalid values remain refused. Output redirects to protected paths
and pipelines to writers remain refused too. The existing protected-reference scan and
lexer are unchanged; the guard remains best-effort, not a sandbox.

#### Named scripts

Only these exact interpreter/path pairs qualify, with no `./`, variable, glob or
alternate spelling and no preceding directory change:

- `node .cratis/ai/hooks/scripts/cratis-check-pr.mjs`: `--strict`, and value options
  `--body-file`, `--label`, `--add-label`, `--remove-label`, `--pr`, `--base`, `--repo`.
  Values must be nonempty literal words, not start with `-`, and not be globbed.
- `bash .cratis/ai/hooks/scripts/cratis-cleanup-worktrees.sh`: `--dry-run`, `--quiet`,
  `--no-fetch` only.

This is not permission to run arbitrary corpus scripts: `cratis-check-handoff.mjs`
and all other scripts remain refused. Redirect destinations and chained commands
are still checked separately.

The only global Git option exemption is a single separate `-C <dir>` with a literal,
non-empty directory word not starting with `-`, followed by exactly one of these tails:
`status --short`, `rev-parse HEAD`, `branch --show-current`, or `tag --list <pattern>`.
The tag tail takes exactly one pattern not starting with `-` (for example, `'*7.321*'`).
Those metadata tails accept no extra words. Literal `git -C <dir> add` and `commit` also qualify,
with the ordinary per-verb option checks above. Attached `-Cdir`/`-C=dir`, repeated `-C`, other verbs and
all other global options (`-c`, `--git-dir`, `--work-tree`, `--no-pager`, `--exec-path`, etc.)
remain denied in this reference allowlist, apart from the narrow index-only restore entry above. `-C` gives **no protection** from a hostile repository's configuration:
fsmonitor, hooks, pager and diff/textconv helpers can still run. This is a syntax filter,
not a repository sandbox.

Known limitations of the same kind (both need control of the local environment or Git
configuration, which the guard cannot see):

- Plain `rg` forms that were already accepted (`-n`, `-l`, `-i`, `--files`) do not require
  `--no-config`, so a `RIPGREP_CONFIG_PATH` set in the environment can add options such as
  `--pre`. Only the flags admitted for #1255 require a literal `--no-config`; requiring it for
  every `rg` would refuse the most common read-only searches.
- Already accepted `git diff` forms (for example `-p` or `-U2`) run an inherited
  `GIT_EXTERNAL_DIFF` program. Controlling the environment already implies code execution,
  so the guard does not try to detect it.
- `git add <file>` runs any `filter.<name>.clean` driver defined in Git configuration for a
  path that `.gitattributes` assigns to that filter.
Git format values containing `%(` are not accepted. Index/commit operations are deliberate
allowances, not general shell execution permission. Output-to-file options such as
`git diff --output=...` are never exempt, even with a non-protected destination on a line
that references a protected file.

`gh` (apart from the literal publish shape above), `ag`, `sort`, `uniq`, `cut`, `jq`, `yq`, `less`, `more`, `stat`,
`file`, `diff`, `cmp`, checksum tools, `realpath`, `dirname`, `basename`, `which` and `type`
are not on this list: their option surfaces are deliberately not analysed here.

Assignment prefixes and assignment-only commands are not allowlisted. Neither are wrappers,
evaluators, shells or writer verbs. `pushd` and `popd` are **not** allowlisted when a
protected reference exists. The restricted literal `cd` read-chain exemption still refuses
`cd .claude && echo x > settings.json` without inferring write destinations. Shells refuse regardless of stdin descriptor, lone `-`, or
`-c` option spelling. Unparsed complex syntax, including substitutions and heredocs, refuses
once a protected reference exists. Separately, bounded static analysis of nested shell commands
tracks destructive scopes; it never executes those bodies or inspects archive contents.

Even an allowlisted command may not redirect output to a protected or non-literal target
(`$`, backticks or pathname patterns). Literal ordinary output is permitted, for example
`grep -n version package.json > /tmp/v.txt`; descriptor duplication such as `2>&1` is fine.
`cat package.json`, `git diff -- package.json`, `git commit -m "Update package.json"` and
`ls -la .env.example` are allowed reads/explicit index operations. `head -n 20 .env.example`
is allowed too: the write policy protects that file, but reading is not writing (the secrets
guard independently governs reads). `cp .env.example .env` refuses. Use the edit/write tools, or report
the intended change; those tools retain their own protection and are not a bypass.

Parser/classifier failures and bounded work limits fail closed (128 KiB command text,
256 distinct candidates, 256 words per simple command, 64 simple commands, 64 existing glob
matches and a bounded glob-intersection state space). Pattern and tree references can make
this deliberately over-conservative.

This is **best-effort, not a sandbox**. Runtime names assembled from variables without a
protected name appearing literally remain outside the reference fallback; known scoped mutators
refuse unresolved destinations. Aliases/functions, external scripts, tool configuration/hooks and
symlinks created during execution are not generally modeled. Inventory is a point-in-time check,
not a TOCTOU guarantee. Archive members and arbitrary copy payloads are not inspected; modeled
destinations and existing protected descendants do not establish payload safety.
OS permissions/sandboxing remain the primary boundary. Do not use another
route to work around a refusal.

Generated-file headers do not trigger a block in either write guard. Regenerating proxies with
`dotnet build`, staging, restoring, committing and direct writes (including copies, moves and
redirections) are allowed for generated files only when no other protected category or destructive
scope applies. Generated status does not exempt whole-worktree rewrites. For durable
proxy changes, change the C# source and rebuild rather than hand-editing generated output.
Other protected classes still apply regardless of a generated header.

### Dependency-manifest writes

The policy comes from the **session**, not from the file being written. The session repository is
`CLAUDE_PROJECT_DIR` (else the checkout that holds the installed hook; in Pi, the working directory
Pi was started in). Its `.cratis/ai.json` `allowDependencyManifestWrites` decides; without a boolean, manifest
writes are allowed **silently by default** when that repository's Git `origin` points to
`github.com/Cratis/<repo>` over HTTPS or SSH (including `git@github.com:Cratis/<repo>.git`;
host and owner are case-insensitive). A missing or non-Cratis origin keeps the block.

The repository that owns the write target is consulted only to **tighten** the decision. The hook
resolves it from the target, resolving relative paths against the tool's working directory, lexically
collapsing repeated separators, `.` and `..`, then walking up to the nearest existing directory for new
files; that directory is resolved physically before Git lookup, so symlinked directories use the
repository they actually point into. The write is allowed only if the session policy **and** the target
repository's own policy (same rule: its setting, else its Cratis origin) both allow it. A target's `true`
or Cratis origin can never unlock a session that blocks, so an agent-created repository cannot opt itself
in. A target outside any Git repository is blocked, and so is any session whose repository cannot be
determined. `.cratis/ai.json` is itself a protected control, so the agent cannot edit the session policy.
Installed corpus files and selected profiles do **not** prove organization
ownership: consumer applications can have exactly the same installation and profiles.

Set a repository-owned boolean in `.cratis/ai.json` to override that default in both Claude Code
and Pi:

```json
{ "allowDependencyManifestWrites": false }
```

`false` re-enables the manifest block in a Cratis repository; `true` allows manifest writes
in any repository, for targets that do not themselves block (see above). Merge this property into the existing configuration. An absent
or non-boolean setting uses the origin-based default (an unparsable file protects the whole repository; see below). This setting never permits `.env` writes.
The protected basename list includes `package.json`; it follows the same session/target manifest policy.

This allowance is not authorization for unrelated upgrades: keep changes task-focused and
call out version bumps in the PR description. Other repositories retain the rule requiring
an explicit request; their setting is a mechanical opt-out, not a change to that rule.

#### Repository-declared protected paths

A repository can add its own agent-control paths with `protectedPaths` in its `.cratis/ai.json`:

```json
{ "protectedPaths": ["docs/release/*", "RELEASE.md", "deploy/"] }
```

Both the Write/Edit guard and the shell-write guard treat these exactly like the built-in controls:
same case-insensitive matching, same symlink and `..` normalisation, same
deny message and the same `CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1` override. The file read is the
`.cratis/ai.json` at the root of the repository that owns the target path, not the session's; globs are
relative to that root.
The list is additive: it cannot remove or weaken a built-in control, and `.cratis/ai.json` stays protected.

A declared entry takes one of three shapes, so exactly the same literal-prefix machinery as the built-in controls
(`.pi/extensions/*`, `.claude/settings.json`) protects it for every command shape, folder operands included (`rm -rf`,
`mv`, `rsync --delete`, `cp -r`, `tar -C`, `unzip -d`, `ln -sfn`, `find -delete`, `cd dir && …`):

- a literal **file** path: `tools/guard.sh` (a folder operand that contains it is protected too);
- a literal **folder** with a trailing `/`: `hooks/` (everything under it);
- a literal folder followed by a whole final segment `*`: `hooks/*` (the same as `hooks/`).

Segments use only `A-Z a-z 0-9 . _ - /`; a leading `./` is ignored. A `*` anywhere else is **not accepted**: inside a name
(`*.sh`, `settings*.json`, `src/*.ts`, `a*/b`), in a leading or middle segment, `**`, or alone. A name wildcard
crosses `/` for single files but cannot be matched against a folder operand, so it would be enforced for `Write` yet
missed by `rm -rf src/tests`. Also refused: `..`, `.` segments, empty segments, absolute paths and any other
character (`( ) | ! @ + ? [ ] { } \`, spaces, quotes, `$`, control or non-ASCII). Declare the folder, or the exact files.
Every enclosing repository's list applies, so a nested `.git` file or directory never hides the policy of an
ancestor repository (this holds for the built-in controls too).

Fail closed: if `.cratis/ai.json` cannot be read as one JSON object, or `protectedPaths` is not an array of at most 256
entries of the accepted shapes, the declared intent is unknowable, so **every** path in that repository is protected. The
deny message names `protectedPaths`, the first offending entry (when it can be found) and the accepted shapes; the
declaration is rejected rather than ignored so a mistake is noticed. An absent or `null` `protectedPaths` declares nothing.

**Blocked outright** (`PreToolUse` on `Bash`, exit 2): a `cratis chronicle` command that is not
read-only. The **cratis-chronicle-cli-operations** skill makes `--yes` the authorization boundary for
a live store and says a request to diagnose does not authorize a mutation; this guard enforces that.

- **Allowlist, failing closed.** Every command below `cratis chronicle` is checked against the
  read-only allowlist in `scripts/cratis-store-mutations.json`. A known mutation (replay,
  retry-partition, clear-quarantine, jobs stop/resume, recommendations perform/ignore, users,
  applications and subscriptions add/remove, plus login, logout, report-error and the interactive
  workbench) is blocked with what it changes; a command on neither list — including one a newer CLI
  adds — is blocked as unknown. `-h`/`--help` and `-v`/`--version` are always allowed.
- **Where it looks.** Every `cratis` in command position: at the start, after `;` `&&` `||` `|`
  `&`, inside `$( )`, backticks and `( )`, behind environment assignments
  (`CHRONICLE_CONNECTION_STRING=… cratis …`), keywords (`if`, `then`, `do`, …) and wrappers (`rtk
  proxy`, `env`, `sudo`, `timeout`, `xargs`, `nohup`, …), in the script of `bash -c` / `sh -c` /
  `eval`, and in text piped, redirected or here-documented into a shell. A path segment
  (`~/repos/cratis/Chronicle`), a file name (`cratis.json`), a quoted argument
  (`grep 'cratis chronicle …'`) and a here-document fed to anything but a shell are not commands.
- **Options before the command path.** The global and group options (`--server`, `-o`, `-q`,
  `-y`, `-e`, `-n`, `--debug`) are skipped with their values wherever they appear. An option the
  guard does not know, placed before the command path, makes the command impossible to classify, so
  it is blocked.
- **Out of scope.** Every other group — `ai`, `arc`, `context`, `llm`, `screenplay`, `prologue`,
  `completions` — and the top-level commands (`init`, `new`, `render`, `run`, `update`, `version`,
  `get-started`, `llm-context`) are always allowed. Several of them change local files or
  configuration; guarding them is a separate decision, not part of this one.
- **What it cannot see.** It reads the command text, so `cratis` reached through a variable, an
  alias, a shell function, a script file, or another language's process API is invisible. It is a
  guardrail against an agent reaching for `--yes`, not a sandbox.
- **The block message** lists each refused command path and its effect, tells the agent not to retry
  or work around the guard, and asks it to report the exact command, the target context or server,
  what it changes and why, and to ask the user.

A person who has authorized a mutation sets `CRATIS_HOOKS_ALLOW_STORE_MUTATIONS=1` in the
environment the harness was started from. The hook reads its own environment, so an assignment
inside the command (`CRATIS_HOOKS_ALLOW_STORE_MUTATIONS=1 cratis …`) changes nothing.

### Pull-request bodies

The Bash guard is a no-op unless **both** target-repository opt-in conditions hold: the target is under
`github.com/Cratis/`, and its `.github/workflows` contains a reusable Cratis/Workflows
`verify-pull-request-policy` caller. The legacy `verify-release-notes`, `verify-semver-label` and
`verify-release-intent` callers it replaced are still recognized. Installing the corpus or `@cratis/pi` alone does not opt in a
consumer or personal repository. This scope applies to both Claude Code and Pi; the direct checker
remains available explicitly in any repository. As in `gh`, an edit's PR URL takes priority over
`--repo` / `-R`, then literal leading or inherited `GH_REPO`, then the current directory's `origin`.
Cross-repository commands use the target's workflow
callers, not the checkout's; an unavailable remote opt-in lookup blocks rather than bypassing the guard.

In opted-in repositories, the Bash guard checks literal `gh pr create` and `gh pr edit` commands, also behind leading environment assignments, `env`, `command`, `rtk` or
following shell separators. Inline `--body` / `-b` is refused: write the body to
`.ai-work/pr-body.md` and use `--body-file` / `-F`. It applies `--label`, `--add-label` and
`--remove-label` to the current PR labels and requires exactly one release intent. A label-only
edit checks the current body too. Variables, aliases, shell functions, nested shell scripts and
script files are outside its scope; guarded option values must be literal paths or labels.
Shell comments and here-document payloads are not executable commands. If an earlier redirection
or `tee` in the same tool command writes the guarded body file, the command is blocked: **write the body
file first, then run `gh pr create/edit` in a separate command**. The guard reads files before
execution, so it cannot validate a body that the command has yet to write, even if an older file
already exists. Dependabot's generated description remains exempt (including GitHub CLI's
`app/dependabot` bot identity), but its release-intent label is still checked.

A release that changes a hook script or its wiring must say in its release notes that consumers run
`cratis ai update`: hooks are managed files, so a fix reaches a repository only once it updates.

The direct checker exits non-zero, with remediation text, in a `github.com/Cratis/` repository whose
workflows hold no policy caller (none of the recognized callers above): without one, nothing enforces the
pull-request contract there, and a pass would claim otherwise. A repository outside Cratis still falls back to
the reviewed pin below, and the Bash guard stays a no-op where there is no caller. A contract spec in the AI corpus's own
verification runs the checker over vendored copies of the callers Cratis/Workflows publishes; with
`CRATIS_CONTRACT_LIVE=1` it compares them with Cratis/Workflows `main`.

Run the same checker directly:

```bash
node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file .ai-work/pr-body.md --label patch
node .cratis/ai/hooks/scripts/cratis-check-pr.mjs --body-file .ai-work/pr-body.md --pr 123 --strict
```

The checker fetches both marked programs (`release-notes` and `release-notes-drift`) from
Cratis/Workflows' `verify-pull-request-policy.yml` at the ref in the repository's own policy caller,
and ignores the other programs marked in that file. Without a policy caller it fetches them from
`verify-release-notes.yml` at the ref in a legacy release-notes caller. If there is neither,
it uses the reviewed pin `40125b4fcae388e62ed9471edfffd0e991422f0a`. Floating callers such as `@main`
fetch the programs at that ref; if the fetch fails, they use the bundled programs from the reviewed
pin with a warning, so body validation is never silently skipped. Programs receive only the proposed PR
metadata and `PATH`, `HOME`, and `LANG`, not inherited credentials or Node runtime options.
The exact programs are cached by workflow blob SHA under
`${XDG_CACHE_HOME:-~/.cache}/cratis/verify-pull-request-policy/<ref>/<sha>.cjs` for a policy caller and
`${XDG_CACHE_HOME:-~/.cache}/cratis/release-notes/<ref>/<sha>.cjs` otherwise. Offline, the newest complete
cached copy for that same pin is used with a warning. With no cache it reports **unchecked** and
exits **3**; the hook passes through with that warning. Successful checks are silent in hook mode;
real warnings go to Pi's context or Claude Code's JSON `systemMessage` and `additionalContext`. Exit **0** means no violations; **1** means invalid notes or
release intent. `--strict` makes warnings (including a cached-rule fallback or an unavailable
diff comparison) fail too. `no-release` bodies may omit the change list (for example, a summary-only
internal change); other release-note contract violations still fail, rather than being exempted.

The drift program compares committed `HEAD` with `origin/<base>` (default: the repository's
default branch, normally `main`), so commit the intended changes and fetch the base before the
final check. Drift is advisory without `--strict`; re-read the note against the diff after
merging or rebasing main. The local checker requires Node and Git; fetching rules and live PR
labels also needs authenticated `gh`. Unrelated commands exit before checking for Node; when Node
is missing, relevant PR commands in locally opted-in repositories warn rather than claiming a pass.

**Flagged** (`PostToolUse`, exit 0 + context):

| Pattern id | Rule | Detects |
|---|---|---|
| `cratis-automap-call` | 10 `[contract]` | `.AutoMap()` in a file that never calls `.NoAutoMap()` |
| `cratis-ieventlog-in-handle` | 14 `[contract]` | `IEventLog` in a `Handle(` signature, wrapping across up to 5 lines |
| `cratis-nullable-event-property` | 6 `[contract]` | a nullable property inside a type declared with `[EventType]` |
| `cratis-route-on-readmodel` | 12 `[contract]` | `[Route(` inside a type declared with `[ReadModel]` |
| `cratis-controller-base` | 1 `[contract]` | `: ControllerBase` in a file that imports `Microsoft.AspNetCore.Mvc` |
| `cratis-primereact-dialog-import` | 16 `[convention]` | `from 'primereact/dialog'` |

The two `within_type_attribute` patterns are not line greps — the scanner tracks C# attribute
blocks and type scope (positional record, multi-line declaration, or braced body), so a nullable
property is only reported when it really sits inside an `[EventType]`.

### Advisory slice scope and migration review

The quality gate calls `scripts/cratis-slice-scope-report.sh` with its changed paths on stdin.
It recognizes only `Source/<Module>/<Feature>/<Slice>/<Slice>.cs` carrying a model-bound
`[Command]` or `[ReadModel]` attribute. For each recognized slice it lists changed paths outside
that folder as **seam or out of scope**; use that list for the delivery record's shared seams.
For a changed anchor it notes a missing `when_*` specification under the slice. It does not
judge whether a seam is authorized or whether existing specifications cover the contract.
Unrecognized layouts are skipped silently; report failures never fail or bypass the real gates.
The output is advisory in normal and dry-run modes, never verification evidence.

The PostToolUse `cratis-append-only-migration` reminder likewise only asks for review of
`Source/**/Migrations/*.cs` carrying `[Migration(`, excluding model snapshots. It cannot tell
whether a migration is committed or applied, so it never blocks a legitimate uncommitted edit.
Read `cratis-arc-ef-core-migration` for migration generation and application.

The slice-scope and specification-presence report takes the idea of node Build-Kits
`check-commit-scope` checks, with original wording. The migration reminder is copied and
translated from classic `build-state-change` and node `append-only-migrations` to EF Core.
Both credit Martin Dilger and Nebulit GmbH's
[Eventmodelers Build-Kits](https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits), used with
their explicit consent. Slice-only scope checks do not replace the repository's completion gate.

### Project-specific gate configuration

Shipped defaults live in `.cratis/ai/hooks/scripts/quality-gates.json`, not `.cratis/ai/quality-gates.json`.
Project overrides live in `.cratis/ai/quality-gates.project.json`. `CRATIS_HOOKS_GATES=<path>` replaces
the defaults file; the project overrides still merge over that replacement by gate id.
The shipped gates discover the repository's own solution and package, so most repositories need no
configuration at all. An eligible root workspace or solution keeps repository-wide dispatch. Without
one, discovery uses only each gate's matching, non-excluded changes and runs it once per affected
project directory, choosing the deepest containing project for each path. A repository
that needs a different location or has changes outside several candidate projects states only what differs in its own
`.cratis/ai/quality-gates.project.json`, which the gate merges over the managed file by gate id:

```json
{ "gates": [ { "id": "frontend-lint", "workingDirectory": "Source/App" } ] }
```

That file is project-owned and outside the managed manifest. **Do not put project facts into
`scripts/quality-gates.json`**: it is Cratis-managed, so the next managed update either reports it as
drift or replaces it, and the repository silently loses its own configuration. An override naming a
gate that does not exist is reported on stderr rather than ignored, and an unreadable override leaves
the managed gates running unchanged.

**Gated** (`Stop`, exit 2): the app-pinned commands from the Quality Gates table in
`general.md` and the steps in [`agent-stop.md`](./agent-stop.md) — Debug build, specs, Release
build (with `-p:CratisProxiesSkip=true -p:CratisProxiesOutputPath=` per `general.md`, so the proxy generator does not
re-run and touch already-correct generated files), frontend lint / compile / compile-specs /
test.

## Handoff checker

The `cratis-session-handoff` skill runs the harness-neutral validator before ending:

```bash
node .cratis/ai/hooks/scripts/cratis-check-handoff.mjs .ai-work/<task>/handoff.md
```

It checks the fixed template, paths, watch actions, branch/HEAD and state-note freshness.
With no path it selects the newest `.ai-work/*/handoff*.md`. Use `--repo <dir>` or
`--state-note <path>` to override those inputs, `--json` for one report object, and
`--strict` to promote warnings to errors. Exit **0** means no errors, **1** means
validation failed, and **2** means invalid arguments or an unreadable/non-handoff input.
Git checks degrade to explicit skips offline or outside a repository; no network is used.

This is not an agent-stop hook: a hook cannot reliably choose the active handoff,
a moved-HEAD warning must not trap a deliberately ending session, and Pi has no
turn-end hook. Follow-up: consider Stop wiring when a handoff newer than the last
commit can be identified without guessing; keep the standalone command portable.

## The package drift guards

Three scripts sit outside the three layers and are not bound to a hook event: run
`scripts/validate-package-subpaths.sh` directly and it chains `validate-type-references.sh` and
`validate-package-imports.sh` over the same roots. They check the corpus text against the packages a
repository actually has installed, so they are meaningful only where `node_modules` or a NuGet cache
exists. The corpus's own structure, catalog and adapters are verified in the `Cratis/AI` repository
before anything is published; a consuming repository checks its installed copy with `cratis ai status`.

### Package subpath existence — `scripts/validate-package-subpaths.sh` (warn)

Every other drift guard asserts that a string should *not* appear. This one is the other direction,
and the only guard that knows what a package is. It extracts each `@cratis/<pkg>/<subpath>` the
corpus names — fenced blocks, inline spans and table cells alike — from `.cratis/ai/rules`, `.cratis/ai/skills`,
`.cratis/ai/agents` and `.cratis/ai/prompts`, then resolves it against the `exports` map of the package installed
in `node_modules`. The exports map is exact and machine-readable, so a miss is a genuine miss.
`.cratis/ai/hooks` is deliberately *not* one of the default roots — this page names bogus subpaths as
examples, and a guard that reports its own documentation is a guard people switch off.

It exists because nothing in the repository could catch documenting
`@cratis/components/Notifications` (a subpath that first ships in **3.0.0**) while the pin is
**2.6.1**. A prose-pattern matcher has no notion of a package, a version, or an exports map; a
developer following the corpus got a module-resolution failure.

**Warn, never fail — the tradeoff.** The observation is exact but the conclusion is not: "the corpus
names an API that does not exist" and "this repository is pinned behind the version the corpus
documents" look identical from the exports map. This script propagates to every Cratis repository,
and the `ai-corpus` CI job checks out the tree and installs nothing — so failing would be a
permanent no-op in CI while turning repos red locally for their own dependency pin. The warning
names the file, the line and the installed version, and leaves the judgement to a human.

> Every `.cs` / `.ts` / `Source/**` reference below describes what the hooks do in a repository
> that has such a project. Where there is none — a documentation or corpus-only repository — the
> hooks are silent, which is the designed behavior, not a broken setup.

**Silent when it cannot judge.** No `jq`, no `node_modules`, a package this repository does not
depend on, or a package published without an `exports` map: skipped without a word. "Not installed"
is not a finding.

**Version-qualified lines are not drift.** The corpus deliberately documents some 3.0.0+ APIs
against a 2.x pin, marked inline as `(**≥ 3.0.0**)`. A reference is cleared when a line mentioning
it in the same file also carries a version — a dotted number, an `N.x`, or either inequality
spelling. Qualification is judged per *(file, reference)* rather than per line, because the corpus
states a requirement once and then mentions the subpath again unqualified nearby; per-line matching
would fire on exactly the lines someone had just fixed correctly. The check is deliberately generous
in the same direction: it would rather miss a stale line than warn about a correct one.

**What it deliberately does not check.** Named imports (`import { Toaster } from '…'`) are Tier 2's
job, below; .NET types named in prose or in a C# type position are Tier 3's. This tier checks module
specifiers, nothing else.

Run it standalone, optionally over other roots, and add `CRATIS_HOOKS_SUBPATH_REPORT=1` to see every
reference and how it resolved rather than only the failures. It invokes Tier 3 before its own gates
and Tier 2 after its own work, over the same roots, so one call gets all three.

### Named import existence — `scripts/validate-package-imports.sh` (warn)

Tier 2, and the reason it exists is that Tier 1's answer is not the whole question: a subpath that
resolves says nothing about the *names* imported through it. For every
`import { A, B } from '@cratis/<pkg>/<subpath>'` in the corpus — single-line, brace-on-its-own-line,
`import type`, `A as B` (the *imported* name is what has to exist), trailing `//` comments — it
checks each identifier against the `.d.ts` closure of the installed package and warns about the ones
that are not there. `Toaster`, `toastCommandResult`, `PasswordField`, `RatingField` and the rest are
real APIs of `@cratis/components` **3.0.0** and absent from **2.6.1**; Tier 1 caught the three
*subpaths* that moved with them, and the twelve *names* were found only by a human reading package
internals.

**Deliberately permissive, and here is the price.** A name passes when it appears as a *word
anywhere* in the package's `.d.ts` closure — not only in an export position, not only behind the
subpath it was imported from — and the closure follows `export … from '<other-package>'` re-exports
one level out to another installed package. Intra-package barrels (`export * from './X'`) need no
following, because the whole tree is read either way. That admits names the package merely
*references* (an imported PrimeReact symbol, a name in a doc comment) and it will not notice a name
imported from the wrong subpath of the right package. The trade is deliberate: a false warning
trains people to ignore the guard, a missed one costs a stale line. Measured over the corpus's 85
import statements / 134 bindings / 38 distinct *(package, name)* pairs plus a 36-pair all-valid
probe: **zero false positives**, and it still flags all twelve of the 3.0.0 names above when they are
written unqualified.

**Same warn-only, same silence, same version rule as Tier 1.** No `jq`, no `node_modules`, a package
this repository does not depend on, or a package that ships no `.d.ts`: skipped without a word. A
name is cleared when any line in the same file that mentions it also carries a version — judged per
*(file, name)*, for the same reason Tier 1 judges per *(file, reference)*.

**What it deliberately does not check.** Identifiers that never appear inside an `import { … }`:
prose mentions, JSX usages, and C# type positions are all invisible. It reads TypeScript import
statements, nothing else.

Run it standalone over any roots, and add `CRATIS_HOOKS_IMPORT_REPORT=1` to see every binding and how
it resolved rather than only the failures.

### .NET type existence — `scripts/validate-type-references.sh` (warn)

Tier 3, and the only tier that reads .NET rather than TypeScript. Tiers 1 and 2 both start from an
`import` statement, so a type the corpus names *only* in prose and in C# type positions is invisible
to both. That is exactly how `ReactorSideEffect` survived: never a module specifier, never an import,
told readers to return it from a reactor, shown with object-initializer syntax — and never a type in
any Chronicle release. Someone following the corpus wrote code that does not compile.

**The index.** Every `Cratis*` version pinned in `Directory.Packages.props` — or, in the corpus
repository itself, in the tracked pin list `scripts/cratis-nuget-pins.txt`, which names the exact
product versions the skills verify against — plus the Cratis packages those pull in (`Cratis` is a
metapackage), resolved against the local NuGet cache. A pin moves only together with the skill
whose verified version moved.

**Exit codes.** `0` ran (warnings, if any, are on stderr); `1` a `--self-test` expectation failed;
`2` could not run — no pin source, no NuGet cache, or an index that came up empty — with the reason
on stderr. "Ran and found nothing" and "never looked" are different verdicts
(`exit-codes-and-wrappers.md`), and this guard spent its first lifetime erasing that difference by
exiting `0` at the `Directory.Packages.props` gate in a repository that has none (#287).

**Self-test.** `--self-test` seeds the motivating fabrication (`ReactorSideEffect`, in prose, in
attribute position, beside the real names it must be distinguished from) into a scratch corpus and
fails unless the guard names it and keeps the real types silent. Run it after any change to the
extraction rules, the pin list, or the allowlist — a guard that can pass vacuously is worse than no
guard (`guards-and-fuses.md`). Each package's
`lib/**/*.xml` carries `<member name="T:Full.Namespace.TypeName">` — a complete machine-readable type
list — and every other identifier the docs mention is kept as a second, permissive accept list, in
the same spirit as Tier 2's "a word anywhere in the `.d.ts` closure". Names the corpus itself
declares, and names declared in the consuming repository's own `Source/**/*.cs`, are accepted too: a worked
example that writes `public record AuthorRegistered(…)` before using it is not documenting a
framework API. A curated allowlist covers the rest — see below.

**Why it is narrow, and what that cost.** The naive version of this check is the reason the whole
tier nearly did not ship. Of the **1279** distinct PascalCase names it reads across 151 corpus files,
**599 — 47% — resolve nowhere**, because the corpus legitimately invents domain examples
(`AuthorRegistered`, `IAuthorService`), placeholders and prose nouns. A guard that cries wolf 599
times gets switched off, and then it protects nothing. So only two constructs are ever reported:

| Construct | Why it is safe | Measured |
|---|---|---|
| **Attribute position** — `[Name]`, `[Name<T>]`, `[Name(…)]` inside an inline code span or a fenced `csharp` block | attribute brackets are unambiguous C#, and a markdown link cannot live inside a code span, so the syntax alone identifies an API reference; `Name` and `NameAttribute` both count | 686 occurrences, 61 distinct names |
| **Framework-adjacent type token** — any other PascalCase token in a code span or a fenced `csharp` block that resolves nowhere **and** is a strict PascalCase-word-boundary *prefix* of a real Cratis type name | that is the fabrication signature: a half-remembered real family of names with a member coined that was never minted. `ReactorSideEffect` is a prefix of `ReactorSideEffectFailure`; `AuthorRegistered` is a prefix of nothing Cratis ships | takes the 599 unresolved down to **2** |

Both remaining names — `ICommand` and `IQuery`, which do not exist — are cleared by the absence rule
below, because the corpus's own point about them is exactly that. **Zero warnings on the real
corpus.**

**Constructs measured and rejected.** Each was extracted over the whole corpus and its unresolved
names counted before being dropped: `new TypeName` in a fenced `csharp` block (**17** false positives —
example events are constructed but never declared), `IInterfaceName` in a fenced `csharp` block (**17** —
invented example services like `IOrderRepository`), the same in an inline code span (**23** —
TypeScript interfaces and shouty prose such as `IMPORTANT`), and in bare prose (**2**, including the
plural `IDs`). None of them survives the "precision over recall" test on its own. They are all still
*read*; they simply have to earn a warning through framework-adjacency instead of through syntax.

**Three structural exclusions, no allowlist needed.** A token is skipped when it is preceded by `.`
(a member, not a type), when it is ALL-CAPS (`PII`, `IMPORTANT`), and when it is written as
`<Placeholder>` — the corpus's `<Module>/<Feature>/<Slice>` idiom, distinguished from a generic
argument list by the character before the `<`, which in C# is always an identifier character.

**Same warn-only and same version rule as Tiers 1 and 2, plus one of its own.** A name is cleared
when any line in the same file that mentions it carries a version, *or* says the thing does not
exist — `does not exist`, `no longer`, `never use`, `removed`, `deprecated`, `there is no` and
friends. Part of this corpus's job is naming APIs that are **not** real, and warning about a line
whose entire point is that the type is fictional would be the most annoying false positive of all.
The cost is stated plainly: reintroduce a fabrication into a sentence containing one of those
phrases and the guard stays quiet.

**Silent when it cannot judge.** No `Directory.Packages.props`, no local NuGet cache, or a cache
holding none of the pinned versions: skipped without a word. It needs no `jq` and no `node_modules`,
which is why Tier 1 invokes it *above* its own gates rather than beside the Tier 2 call — a backend-
only repository must still get this check. It adds about 1.4 s to the chained run.

**The allowlist — `scripts/type-references-allowlist.txt`.** Thirteen entries, each with a written
justification: ASP.NET Core and BCL attributes that live in ref packs (which ship no XML docs at
all), Orleans and `Microsoft.Extensions.*` attributes from packages that ship none either, `[CliCommand]`
/ `[CliExample]` from the separate `Cratis/cli` repository, the Chronicle **Kernel**'s `WellKnown`,
and `@cratis/fundamentals`' TypeScript `JsonSerializer`. Every one was verified real before being
listed. An entry is a small lie the guard tells itself, so prefer widening the index whenever that
is possible, and never add a name you have not confirmed exists.

**What it deliberately does not check.** TypeScript — that is Tiers 1 and 2. Members, methods and
properties: `Provide()`, `.AutoMap()` and `EventStoreName.NotSet` are all invisible, and a fabricated
*member* on a real type would pass. And a fabricated type that is not a prefix of any real Cratis
name is invisible too — the adjacency filter is what buys the precision, and it is also the ceiling
on the recall.

Run it standalone over any roots, and add `CRATIS_HOOKS_TYPE_REPORT=1` to see every distinct name and
how it resolved rather than only the failures.

## Configuration is data, not code

Neither the pattern list, the gate commands nor the `cratis` command classification live in a
script. A consuming repository customises all three without forking anything:

| File | Purpose |
|---|---|
| `scripts/cratis-patterns.json` | shipped pattern set; its header `$comment` documents every field |
| `scripts/cratis-patterns.local.json` | optional; merged over the above by `id` — add patterns, or set `"enabled": false` to silence one |
| `scripts/quality-gates.json` | shipped gates; `changed` globs decide when a gate runs, `requires` and `workingDirectoryFrom` decide whether it *can* |
| `scripts/cratis-store-mutations.json` | the store-mutation guard's read-only allowlist and known-mutating list, each entry with its reason or effect, and the CLI options it skips; its header `$comment` documents every field and the CLI version the lists were derived from |
| `scripts/cratis-store-mutations.local.json` | optional; its lists are appended to the above. It can classify a command a newer CLI adds, or list a shipped read-only command as mutating (a command on the mutating list always blocks); only a replacement file can make a known mutation read-only |

A gate whose `requires.commands` are not on `PATH`, whose `requires.paths` do not exist, whose
`requires.packageScripts` are not defined in the `package.json` of its working directory (a `g:`
script may instead be defined in the root `package.json` — this assumes Yarn Berry, where a
root-defined `g:` script runs from every workspace, and no workspace `package.json` is inspected), or whose `workingDirectoryFrom` matches
nothing in the repository, is a **no-op with a message on stderr**
rather than a failure — a repository with no .NET solution or no frontend runs no corresponding gate.
With no working-tree changes the script exits silently. An empty plan for a changed tree reports
`cratis-quality-gate: no gates selected — product verification was not performed.` on stderr; this
is not evidence of product verification.

An override in `.cratis/ai/quality-gates.project.json` is merged shallowly: a field it states
replaces the managed one. The one exception is `requires.packageScripts`: an override that sets
`command` without stating `requires` drops the managed gate's `packageScripts`, because they guard
the managed command (`yarn g:compile`), not the replacement. Without that, a repository replacing
`command` would silently turn the gate into a no-op whenever it lacks the managed script. An
override that does state `requires` replaces it whole, so list `packageScripts` again if the new
command needs them.

Every shipped gate ignores the managed corpus and adapter trees (`.cratis/**`, `.pi/**`,
`.claude/**`) through `excludeChanged`, so a `cratis ai update` never runs a repository's application
gates. A repository whose own source lives there, like this corpus, restates `excludeChanged` for the
gates it needs in `.cratis/ai/quality-gates.project.json`.

**No shipped gate names a product's file.** A default that did would activate in exactly one
repository and silently no-op in every other, which is the worst of both: it looks configured and
checks nothing. So the .NET and frontend gates state *what kind of project* they build and let the
gate script find it — `workingDirectoryFrom: ["*.slnx", "*.sln", "**/*.slnx", "**/*.sln"]` runs
`dotnet build` in the directories holding the affected solutions. The frontend gates discover
`package.json` the same way. For each changed path surviving the gate's `changed`/`excludeChanged`
filters, discovery preserves an eligible root project and otherwise selects its deepest containing
project within the first glob holding eligible candidates, running once per affected directory.
The default root-first glob order retains dependent-workspace coverage; explicit glob preferences
remain honored. Unrelated
README edits and excluded `dist`, `bin`, or `obj` changes never influence that selection. A single
eligible project may own source outside its directory; multiple candidates with an uncontained
trigger report `UNVERIFIED` and exit 2, requiring explicit configuration rather than checking one
arbitrary package.

When `.cratis/ai.manifest.json` exists, discovery excludes the installed `.cratis/ai/` tree and
symlinks resolving into it. Without the install manifest, authored corpus packages remain eligible.
Containment resolves paths physically with `cd -P`, including directory symlinks followed by `..`;
both the project-file target and the execution directory must be inside the task-owning repository
and outside the managed tree. This depends on actual targets, not a global exclusion of similarly
named authored directories. Candidate resolution is cached across gates, and path filtering and
prefix selection use batch passes rather than per-path subprocesses.

Gate commands read from `/dev/null`, never the remaining directory list. If some affected directories
run while others have unmet requirements, the gate reports `UNVERIFIED` and exits 2; a wholly
inapplicable gate remains a no-op. Pi preserves the script's diagnostics when planning fails.

The same shipped file therefore activates in application and framework repositories, and reports
an empty plan without running gates in a repository that has no project at all.

**Overriding it.** Set `workingDirectory` on a gate in `.cratis/ai/quality-gates.project.json` to pin
one of several candidate projects. For a replacement defaults file, point `CRATIS_HOOKS_GATES` at a
file anywhere instead of editing the managed file. Neither requires forking the script.
A missing defaults file reports both real configuration paths and runs no gates.

**Per-gate deadlines.** `timeoutSeconds` is an optional integer from 1 to 86400, applied separately
to each command/directory. Unset means no per-gate deadline; Pi's whole-tool deadline still applies
and may expire first. The shipped `backend-specs` gate allows 120 seconds so a long solution-wide
spec run stops with a named diagnostic rather than consuming the entire tool budget. On timeout,
the script stops the command's process group (TERM, then KILL after one second), exits **2**, and
reports **NOT VERIFIED**, the gate, its directory, log tail, and `timeoutHint` (advice, never executed).
Commands that create separate sessions/process groups can escape this cleanup; this is not a sandbox.

The default runs `cratis-run-specs.sh` through the absolute `CRATIS_HOOKS_SCRIPTS_DIR`
exported by the gate, including nested solutions and bundled Pi installations. The runner
requires Node, Bash and Git, the same prerequisites as the hooks (not an additional runtime). It evaluates
MSBuild metadata without building, runs supported built xUnit v3/TUnit/native executables
(or `dotnet <TargetPath.dll>` without apphost), and uses project-scoped `dotnet test --no-build`
only for identified VSTest projects. Restore/build matching Debug outputs first. Missing or
ambiguous metadata/output, custom application entrypoints, failed suites and zero-selected
suites are not passes; unsupported runners need a repository-owned invocation override.

For a large solution, replace the placeholder below with the affected project directory,
TFM and AssemblyName and repeat for affected dependents. Use that executable's filter/report
flags (see [running-specs](../skills/cratis-specifications-csharp/references/running-specs.md)),
not VSTest logger switches. Override `command` rather than raising a timeout without diagnosis:

```json
{ "gates": [{ "id": "backend-specs", "command": ["./<project-dir>/bin/Debug/<TFM>/<AssemblyName>"], "timeoutSeconds": 120, "timeoutHint": "Run each affected project's built spec executable separately; dotnet test <project> --configuration Debug --no-build only for VSTest." }] }
```

This is not automatic affected-project selection: imported/conditional MSBuild references and
linked or shared sources require evaluation to establish coverage safely. The default retains
all solution projects, executing each test project independently rather than silently missing
dependents. Non-test projects are explicitly skipped; a solution with none reports no verified
specifications. A timeout is never a pass. Reports are local under `.ai-work/spec-runs/`.

**Profile note.** The C# patterns are application-profile and scoped to `Source/**/*.cs`, which is
the application source root [`../rules/general.md`](../rules/general.md) documents. A
framework-profile repository (Arc, Chronicle,
Fundamentals, Components — see [`../rules/framework.md`](../rules/framework.md)) has no vertical
slices and should disable them in its `cratis-patterns.local.json`; a repository whose application
source root is not `Source/` re-scopes the `paths` globs there too.

**`CratisProxiesSkip` is the proxy generator's off switch.** From Arc 22.185.1 the generator's
target runs only when `CratisProxiesOutputPath` is non-empty and `CratisProxiesSkip` is not
`true`, so `-p:CratisProxiesSkip=true` skips it even when the output path is set. Before 22.185.1
an empty `-p:CratisProxiesOutputPath=` is the off switch, and older Arc ignores `CratisProxiesSkip`
silently (MSBuild accepts unknown `-p:` names), so the shipped gates pass both. Proxies are
generated and committed by the client, never in CI, so CI builds always skip generation.

The Debug/Release split applies to the shipped client-side local gates only: Release clears the
path, and the committing client's Debug gate does not, because `general.md` makes the Debug build
the canonical trigger for regenerating the TypeScript proxies the frontend phase depends on, and
the client commits the result. A consuming repository's CI never copies the Debug proxy step; it
passes `-p:CratisProxiesSkip=true -p:CratisProxiesOutputPath=` (Skip needs Arc 22.185.1 or
later) in every configuration.

## Unattended runs

Keep hooks active and do not use blanket permission bypass. Prefer a permission allowlist that
refuses unknown calls instead of waiting for a person who is not present. A blocked run reports
the intended action and the permitted alternative; it does not loosen its own controls.
Supply credentials through the environment, never echo them or place them in committed files.
A missing or disabled hook is not evidence that a protected action is safe.

The shipped `permissions.ask` rules (`git push`, `gh pr`) are for a person at a terminal. In
`claude -p` an `ask` rule wins over `--dangerously-skip-permissions`, and with nobody to answer,
the call is denied. A runner whose work includes pushing or opening pull requests answers those
prompts with `--permission-prompt-tool` (an MCP tool that returns an allow decision); `deny` rules
and denying hooks are settled first and still refuse. Do not drop the project settings with
`--setting-sources user` instead: on Claude Code 2.1.280 that also stops the repository's
`CLAUDE.md`, skills and hooks from loading.

## Method lineage

| Idea | Used in | Credit |
| --- | --- | --- |
| Protect agent permissions and hook configuration from its own file tools | Write guard agent-control category | Martin Dilger / Nebulit GmbH, Eventmodelers build kits (`agent-permissions`); idea, our own wording |
| Refuse unknown unattended calls and keep credentials out of output | Unattended runs | Martin Dilger / Nebulit GmbH, Eventmodelers build kits (`agent-permissions`, `bash-guard`); idea, our own wording |

## Escape hatches

Each is an explicit, auditable opt-out — none of them is a default.

| Variable | Effect |
|---|---|
| `CRATIS_HOOKS_ALLOW_PROTECTED_WRITES=1` | bypasses both Write/Edit and shell-write guards, including `.env`, agent controls and installed trees, while set in the harness environment; use only for an explicitly requested protected write. Repository-scoped manifest allowance uses `.cratis/ai.json` instead and never bypasses those protections |
| `CRATIS_HOOKS_SKIP_SCAN=1` | disables the pattern pass |
| `CRATIS_HOOKS_SKIP_GATE=1` | disables the quality gate |
| `CRATIS_HOOKS_GATE_DRYRUN=1` | prints which gates would run, and why, then exits 0 |
| `CRATIS_HOOKS_GATE_TIMEOUT_SECONDS=<n>` | Pi only: stops a `cratis_quality_gate` run after `n` seconds (default 300, maximum 600) and reports it as timed out |
| `CRATIS_HOOKS_PATTERNS=<path>` | replaces the pattern file |
| `CRATIS_HOOKS_GATES=<path>` | replaces the gate file (the project override still merges over it) |
| `CRATIS_HOOKS_ALLOW_STORE_MUTATIONS=1` | allows `cratis chronicle` commands that change a live store; set by the person who authorized the mutation, in the environment the harness was started from |
| `CRATIS_HOOKS_ALLOW_SECRET_READS=1` | allows commands the secrets guard blocks; set by the person who authorized the read, in the environment the harness was started from — an assignment inside the command is ignored |
| `CRATIS_HOOKS_STORE_MUTATIONS=<path>` | replaces the store-mutation guard's command lists (the `.local.json` beside the script still extends them) |
| `CRATIS_HOOKS_SUBPATH_REPORT=1` | prints every `@cratis/*` subpath reference and how it resolved, not only the failures |
| `CRATIS_HOOKS_IMPORT_REPORT=1` | prints every `@cratis/*` named import binding and how it resolved, not only the failures |
| `CRATIS_HOOKS_TYPE_REPORT=1` | prints every .NET type/attribute name the corpus mentions and how it resolved, not only the failures |

## Design constraints

- **POSIX-safe bash**, `set -euo pipefail`, quoted expansions, no `eval`. Verified on bash 3.2
  (macOS system bash) — no `mapfile`, no associative arrays, no GNU-only flags, `LC_ALL=C` on
  every sort and compare.
- **Gate commands are an argv array**, executed directly. They never pass through a shell.
- **`jq` is the dependency for the write, store-mutation, secret, pattern and quality hooks.** The
  write, store-mutation and secret guards refuse every call while it is missing (exit 2, with the
  reason and the install hint on stderr). Without `jq`, the quality gate blocks changed trees with
  an install hint (exit 2); dry runs warn with exit 0. Unchanged trees, non-Git directories,
  Stop-hook re-entry and `CRATIS_HOOKS_SKIP_GATE=1` still exit 0 silently. A person accepting
  unverified turn ends can set that escape hatch in the environment the harness was started from.
  The pattern scan exits 0 with a one-line stderr notice at most once per session (or on each call
  if session state is unavailable). The PR-body hook uses Node instead, and the checker uses Git
  and `gh` as described above.
- **Fail safe.** Malformed config, empty stdin, a missing file, a binary file, a file over 2 MB:
  all exit 0 silently. The one deliberate exception is the store-mutation guard's command lists:
  an unreadable shipped or local list is not an empty allowlist that happens to pass, so every `cratis chronicle`
  command is then blocked with a message naming the file, and a classifier that fails to run blocks
  the command it was given. Commands that never mention `cratis` are unaffected either way.
- **No secrets, no file dumps.** Gate output is capped at `maxOutputLines`; the pattern pass
  prints a path, a line number and a fixed message — never file content.
- **No re-entry.** The `Stop` hook returns immediately when `stop_hook_active` is true, so a
  blocked turn cannot loop.
- **Each pattern fires once per file per session**, tracked under
  `${TMPDIR}/cratis-hooks/<session-id>/`, so a long edit loop cannot flood context.
- **The gate never edits code.** It builds, tests and lints. The one side effect is that a Debug
  build regenerates TypeScript proxies, which is the documented purpose of that build.

## Verifying a change

The scripts read hook JSON on stdin, so they are directly testable:

The pattern pass and the gate both read the repository they are pointed at, so testing them means
pointing them at a repository that *has* the thing under test; where it is absent, expect silence.

```bash
# Pattern pass — expect exit 0, and JSON on stdout only when something matched.
# Run from an application checkout; <Module>/<Feature>/<Slice> is the layout general.md documents.
jq -nc '{session_id:"t", cwd:"'"$PWD"'", tool_name:"Edit",
         tool_input:{file_path:"'"$PWD"'/Source/<Module>/<Feature>/<Slice>/<Slice>.cs"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-pattern-scan.sh; echo "exit=$?"

# Hard block — expect exit 2
jq -nc '{session_id:"t", cwd:"'"$PWD"'", tool_name:"Edit",
         tool_input:{file_path:"'"$PWD"'/Directory.Packages.props", new_string:"x"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-writes.sh; echo "exit=$?"

# Shell-write guard: expect exit 2, then exit 0 for an ordinary destination
jq -nc '{cwd:"'"$PWD"'", tool_name:"Bash", tool_input:{command:"echo x > .env"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-shell-writes.sh; echo "exit=$?"
jq -nc '{cwd:"'"$PWD"'", tool_name:"Bash", tool_input:{command:"echo x > notes.md"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-shell-writes.sh; echo "exit=$?"

# Store-mutation guard, both directions: expect exit 2, then exit 0 for the read-only neighbor
jq -nc '{tool_name:"Bash", tool_input:{command:"cratis chronicle observers replay my-observer --yes"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-store-mutations.sh; echo "exit=$?"
jq -nc '{tool_name:"Bash", tool_input:{command:"cratis chronicle observers list -o plain"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-store-mutations.sh; echo "exit=$?"

# Secrets guard, both directions: expect exit 2, then exit 0 for the projected neighbor
jq -nc '{tool_name:"Bash", tool_input:{command:"kubectl get pods -o json"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-secrets.sh; echo "exit=$?"
jq -nc '{tool_name:"Bash", tool_input:{command:"kubectl get pods -o name"}}' \
  | bash .cratis/ai/hooks/scripts/cratis-guard-secrets.sh; echo "exit=$?"

# Quality gate — show the dispatch plan without running anything
jq -nc '{session_id:"t", cwd:"'"$PWD"'", stop_hook_active:false}' \
  | CRATIS_HOOKS_GATE_DRYRUN=1 bash .cratis/ai/hooks/scripts/cratis-quality-gate.sh
```

The subpath guard takes corpus roots as arguments, so it is testable in both directions without
touching the corpus — point it at a scratch folder holding a known-bad reference, then at the real
roots. A one-sided test passes vacuously; run both.

```bash
# Negative — expect a warning naming the file and line
mkdir -p /tmp/scratch-corpus
echo "import x from '@cratis/components/ThisDoesNotExist';" > /tmp/scratch-corpus/drift.md
bash .cratis/ai/hooks/scripts/validate-package-subpaths.sh .cratis/ai/rules /tmp/scratch-corpus

# Positive — expect silence, and the report to show every real reference resolving
CRATIS_HOOKS_SUBPATH_REPORT=1 bash .cratis/ai/hooks/scripts/validate-package-subpaths.sh
```

Tier 2 is testable the same way, and wants a third run the subpath guard does not: a probe of names
that all genuinely exist. A guard that warns on everything passes the negative test just as well as
a correct one, so prove it stays quiet when it should.

```bash
# Negative — a fabricated name behind a subpath that resolves
mkdir -p /tmp/scratch-corpus
echo "import { CommandDialog, ThisNameDoesNotExist } from '@cratis/components/CommandDialog';" \
  > /tmp/scratch-corpus/drift.md
bash .cratis/ai/hooks/scripts/validate-package-imports.sh /tmp/scratch-corpus

# Discrimination — every name real, expect silence
echo "import { DataPage, MenuItem } from '@cratis/components/DataPage';" \
  > /tmp/scratch-corpus/drift.md
bash .cratis/ai/hooks/scripts/validate-package-imports.sh /tmp/scratch-corpus

# Positive — the real corpus, with the report showing every binding resolving
CRATIS_HOOKS_IMPORT_REPORT=1 bash .cratis/ai/hooks/scripts/validate-package-imports.sh
```

Tier 3 wants the same three runs, and its negative case is the one that motivated it. Put
`ReactorSideEffect` back into a scratch corpus and the guard must name it; a design that misses its
own motivating case is the wrong design.

```bash
# Negative — the confirmed fabrication, in prose and in object-initializer syntax
mkdir -p /tmp/scratch-corpus
printf 'A reactor may return a `ReactorSideEffect` to control where the event is appended.\n' \
  > /tmp/scratch-corpus/drift.md
bash .cratis/ai/hooks/scripts/validate-type-references.sh /tmp/scratch-corpus

# Discrimination — every name real, expect silence
printf 'Return `EventForEventSourceId`, or a `ReactorSideEffectFailure` from an `IReactor`.\n' \
  > /tmp/scratch-corpus/drift.md
bash .cratis/ai/hooks/scripts/validate-type-references.sh /tmp/scratch-corpus

# Positive — the real corpus, expect silence, with the report showing how each name resolved
CRATIS_HOOKS_TYPE_REPORT=1 bash .cratis/ai/hooks/scripts/validate-type-references.sh
```

Run `bash -n` on every script and `jq .` on every JSON file before committing. The owning
repository's verification workflow should keep the hook scripts at **zero**
`shellcheck --external-sources --severity=style` findings and fail on any finding at that severity
or above. Run the same command before committing:

```bash
shellcheck --external-sources --severity=style .cratis/ai/hooks/scripts/*.sh
```

The CI step counts the scripts it checked and refuses to pass on an empty population, so a glob that
stops matching is a failure rather than a silent green. A finding that is genuinely a false positive
is silenced with a `# shellcheck disable=SC…` directive carrying a comment that says why — never by
loosening the severity.

The step uses whatever shellcheck the runner image ships, and prints its version first. Different
versions genuinely disagree: 0.9.0 flags `A && B || C` (SC2015) where 0.11.0 does not, so a local
run can be green while CI is red. The scripts are currently clean under **both** 0.9.0 and 0.11.0.
If a runner image upgrade introduces a new finding, fix the script — the version line at the top of
the step log says which version changed its mind.

## Note on `.claude/settings.local.json`

If that file carries `allow` entries for `Bash(git push *)` and `Bash(gh pr *)`, they win: local
settings take precedence over project settings, so they override the `ask` entries the template
puts in `.claude/settings.json`. Remove them there if you want the confirmation prompt back.
