<!-- cratis-ai-managed: skills/cratis-ai-corpus-authoring/references/checklist.md -->
# Pre-merge checklist

## Content

- [ ] One owner per task; the description selects it without promising siblings that may not be installed.
- [ ] `SKILL.md` is language-neutral, has one default path and one catalog line (what and when) per operation, attribute and option of the latest release; SDK-specific skills carry the exact routing line, and gaps sit in the owning SDK reference.
- [ ] Each supported SDK, checked separately against its latest release tag, has a reference covering its catalog lines, with no unsupported inference, source citations, release history, version numbers, pinned installs, "introduced in", old-release comparisons or explicit default arguments; a `cratis-migrate-*` skill may name the versions it moves between and still cites no source. Still-supported guidance is rewritten to current idioms, not deleted.
- [ ] A reader can start, pick the native example, observe success and recover. Examples parse or run where practical, with limits recorded; fragments are labeled; mark a partial Screenplay fence with `excerpt` in its info string (```` ```play excerpt ````), because `screenplay-examples.spec.ts` compiles every other `play`/`screenplay` fence in the skills, and the pattern is taught rather than delegated to external docs.
- [ ] Agents state inputs, permitted reads and writes, handoffs, stop conditions and a verifiable return; review-only roles are `readonly` without `Edit` or `Write`; frontmatter uses only `name`, `description`, `tools`, `readonly`, `modelTier` and, for a reviewer that must differ from the writer's provider, `reviewIndependence: different-provider`. Agents, hooks and prompts install independently of the skills they name, so each names a safe fallback or stop when a skill, rule or tool it names is absent.
- [ ] Rules pay their loading cost: scoped globs are narrow, Copilot `applyTo` is a plain glob string, `general.md` stays within its byte ceiling, shared safety stays inline, and a destination exists before a recipe is removed.

## Selection

Check the CLI and the standalone Pi package separately; they differ in reference filtering, `profile:` rules and language-scoped rules (see the channel table in [Corpus pieces](corpus-pieces.md)).

- [ ] Every owning profile lists the skill; `languages` is omitted rather than `[]`; a new profile declares purpose, composition, targets and languages, and its ID is in `manifest.json`.
- [ ] **CLI preview.** From an empty scratch directory, with input redirected so nothing prompts, run once with no language and once per affected language:

  ```bash
  cratis ai install --source <corpus-checkout> --harnesses claude --profiles <profile> --languages <language> --dry-run < /dev/null
  ```

  Without a terminal, `--harnesses` and `--profiles` are required and an omitted `--languages` means no language filter; at a terminal, omitted options are prompted for instead. Repeat for an unrelated profile and confirm the piece is absent.
- [ ] **Install fixtures.** `cratis ai test --source <corpus-checkout> --install-only` passes; an important selection property is pinned in a conformance fixture.
- [ ] **Pi package.** The adapters test subset passes; add a Pi package case when a selection that matters differs from the CLI (composed `profile:` rules, language rules with no languages configured, unregistered skills that the package never packs).
- [ ] Required references and handoffs are reachable in each selection, nothing unexpected loads, links exist only where source installation implies target installation, and rules are named with their installing profile rather than linked.

## Static gate

- [ ] In the corpus checkout, regenerate from canonical inputs, inspect generated changes rather than editing mirrors, and run in order, requiring exit zero from each:

  ```bash
  yarn workspace @cratis/harness-setup run setup
  yarn workspace @cratis/harness-setup run check
  yarn workspace @cratis/ai-verification run verify
  yarn workspace @cratis/ai-verification run test:corpus
  git diff --check
  ```

  Also run `yarn workspace @cratis/ai-verification run test:adapters` when rules, agents, hooks or profiles change (`test:affected` selects affected suites). Recheck moved relative links and reference contents after repairs.

## Accounting and review

- [ ] The loss ledger has no unresolved supported behavior, and shared defaults are rechecked across adjacent skills.
- [ ] A review from a different provider family covers source correctness, baseline omissions and a task attempted from the installed result alone.
- [ ] A held-out evaluation exists for a big change (see [Evaluation](evaluation.md)); otherwise behavior is reported unverified, and requested model checks ran against the final frozen content. Blockers are reported before approval to ship.
