<!-- cratis-ai-managed: skills/cratis-ai-corpus-authoring/references/corpus-pieces.md -->
# Corpus pieces and how they install

## How the corpus reaches an agent

Two channels install a profile selection, and they select differently, so check every change in both:

- **`cratis ai` CLI** (`install`, `update`, `status`, `uninstall`): copies the selection into the consumer's `.cratis/ai/`, records the selection in `.cratis/ai.json` and owned files in `.cratis/ai.manifest.json`, and links each selected harness (Claude, Codex, Copilot, Cursor, OpenCode, Pi) to that copy.
- **`@cratis/pi` package** (standalone Pi): reads the consumer's `.cratis/ai.json` and serves skills and rules from the corpus packed inside it, which holds only skills some profile lists. It steps aside when `.cratis/ai.manifest.json` exists, and exposes every catalog skill when there is no `.cratis/ai.json`.

The plugin marketplace entries (Claude, Codex, Copilot, Cursor) also expose the whole `skills/` directory, with no profile or language filter.

Both channels include every profile named in the selection, plus each profile it composes that lists a selected language, lists `language-agnostic`, has no `languages`, or when no languages are selected. The installed skills are the union of the included profiles' `availableTargets`; linking to a skill never installs it. `rules/general.md` always loads.

| Behavior | CLI | Pi package |
|---|---|---|
| `references/<language>.md` and `references/<language>-<topic>.md` | Installed only for selected languages (all when none are selected); `react` also selects TypeScript | Whole skill directories ship |
| Rule with `profile: cratis/<id>` | Needs that ID or a descendant named directly in the selection; composition does not count | Matches the composed selection |
| Rule whose globs all name one language's files | Installed only when that language is selected, so an install naming no languages gets none | Kept when no languages are configured |
| Path-scoped rules | Installed as files each harness loads by path (Copilot through generated instructions) | Only universal rules enter the system prompt; scoped rules attach when a matching file is touched |
| Agents, prompts, hooks | Installed for every profile (agents filtered by a profile's `agents` list) and linked into each selected harness | Only its extensions load (hooks, MCP, path guidance); agents and prompts are not served |

## Corpus pieces

- **Skill** (`skills/<name>/SKILL.md`): one task a reader cannot complete with the existing skills; split only when trigger, default, exclusion or done-condition differs.
- **Neutral reference** (`references/<topic>.md`, including `react-<topic>.md`): conditional detail installed for every language; link it from the `SKILL.md` body with the condition for reading it, one level deep.
- **Language reference** (`references/<language>.md`; csharp, typescript, kotlin, java, go, elixir or python): native code for one SDK; reached only through the routing line, never linked from a neutral file, because a filtered install omits it.
- **Language topic split** (`references/<language>-<topic>.md`): when one language reference grows too long; linked only from that language's `references/<language>.md`.
- **Script** (`scripts/`): a repeatable mechanical operation; see MCP tools and scripts below.
- **General rule** (`rules/general.md`): facts every session needs; keep within its byte ceiling and keep safety behavior inline rather than behind a pointer.
- **Scoped rule** (`rules/<name>.md`): a constraint that holds regardless of task, as short imperatives each with its reason, plus a backtick pointer to the teaching skill. Ship anything an analyzer, lint, hook or CI can check as that check.
- **Agent** (`agents/<name>.md`): a delegated role, only when isolation matters; keep user-authority decisions in the main session and knowledge in skills.
- **Prompt** (`prompts/<name>.prompt.md`): a workflow the user starts by name; the CLI installs it for every profile as the `<name>` command in Claude, Cursor, OpenCode and Pi and as a Copilot prompt file (Codex receives none). Give it a `description`, hand off to the owning skill and rules instead of restating them, and apply the same timelessness review.
- **Profile** (`profile-catalog.json` entry, its ID also in `manifest.json`): a selectable audience; see Profile entries below.
- **Optional case files**: per-skill routing and output cases for development; see [Evaluation](evaluation.md).
- **Retirement**: add the old name to the verification's `retiredSkills` list, name the successor for each retained capability and move any case files.
- **Generated adapters** (`harnesses/<harness>/`, including Copilot instructions and Pi and OpenCode agents): regenerate, never hand-edit.

## Skill frontmatter

- `name`: equals the directory; 1–64 lowercase letters, digits and single hyphens, never `anthropic` or `claude`; new skills are `cratis-<area>-<task>`.
- `description`: 1–1,024 characters, no angle-bracket tags, starting `Use when` or `Use before`, neutral voice.
- `license`: the license name or bundled license file, when the skill carries one; a vendored skill keeps its upstream license and notice.
- `compatibility`: 1–500 characters of environment requirements, only when the skill needs a specific environment.
- `metadata`: vendor-specific values, as strings.
- `metadata.cratis-hint-paths`: for a skill tied to a file area; one double-quoted line of space-separated globs. After a write or edit to a matching file, Pi's path guidance tells the agent to read the skill unless it is already in context; only Pi uses it.
- `allowed-tools`: tools the skill may use without asking, where the harness honors it.

## Rule frontmatter

- `applyTo`: the file globs, as one comma-separated plain glob string; generated Copilot instructions use it.
- `paths`: the same globs as a YAML list, for harnesses that load rules by path.
- `profile`: `application` (any selected `cratis/application` profile), `framework` (any selected `cratis/engineering` profile) or `cratis/<id>` (see the channel table); omit to install for every profile.
- `audience`: `public` or `engineering`; required on every rule but `general.md`. Verification fails an unmarked rule and an engineering rule whose `profile` a public profile can reach.
- **Language and documentation scope:** globs that all name one language's extensions make the rule language-scoped (see the channel table); the CLI installs a rule whose globs name only `md`/`mdx` files only when `cratis/documentation` is selected; a rule scoped to its own file is read on demand, so never widen that glob.

## Agent frontmatter

- `name` and `description`: the role and when to delegate to it.
- `tools`: a YAML list from `Read`, `Grep`, `Glob`, `Bash`, `Edit`, `Write` and `Agent`, granting exactly the promised work; generation fails on any other name.
- `readonly: true`: for review-only roles; generation fails when such an agent also lists `Edit` or `Write`.
- `modelTier`: `scoped`, `strongest` or `reviewer`, which each consumer binds to a model; reviewers use `reviewer`. Never write a native `model`, which fails generation because model IDs are not portable.
- `reviewIndependence: different-provider`: on a reviewer whose verdict must come from a provider family other than the writer's; when the harness cannot honor it, the review report states `single-provider`.
- **Body:** inputs, permitted reads and writes, handoffs, stop conditions and a verifiable return contract, plus a safe fallback or stop when a named skill, rule or tool is not installed, because an agent can install without the skills it names.

## Profile entries

- `id`: the `cratis/...` identifier, also listed in `manifest.json`; take existing IDs from `cratis ai profiles list`.
- `availableTargets`: the skills the profile installs.
- `composes`: profile IDs included with it, subject to their `languages`.
- `agents` (public profiles, optional): agent file stems under `agents/` that the profile installs. Omitted installs every agent; `[]` installs none; a composed profile installs the union of its own and its composed profiles' lists. Verification fails a stem with no `agents/<stem>.md`. An installer that predates the field ignores it and installs every agent.
- `languages`: the languages a composed profile requires; omit for no filter rather than writing `[]`, which the CLI and the Pi package interpret differently. `language-agnostic` always composes.
- `description` and `featured`: shown by `cratis ai profiles list`; featured profiles are offered first in an interactive install.
- Sections: `publicProfiles` for applications built on Cratis, `engineeringProfiles` for Cratis repositories.

## MCP tools and scripts

- **MCP tools:** name the server once, then its protocol tool (the `screenplay` server's `propose-ast` tool), never a harness-prefixed name. Tell the reader to resolve the invocation name from the connected client's tool listing, and for a server the corpus does not register, the user's configured alias, because prefixes differ per harness and a fixed one can address the wrong server.
- **Scripts:** say whether to execute or read the script, with prerequisites, inputs, known errors and the pass signal. Handle known errors inside the script and preserve the wrapped command's exit status, because apparent success after an unperformed check is not verification.
