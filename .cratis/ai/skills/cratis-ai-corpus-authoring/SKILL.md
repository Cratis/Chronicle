---
name: cratis-ai-corpus-authoring
description: Use when adding, changing, reviewing or retiring a skill, reference, rule, agent, prompt or install profile in the Cratis AI corpus, or planning a held-out evaluation of one. Not for product or repository documentation (use cratis-engineering-docs-authoring), and not for choosing which profiles a consumer repository installs (the profiles rule covers that).
license: LICENSE
---
<!-- cratis-ai-managed: skills/cratis-ai-corpus-authoring/SKILL.md -->

# Maintain the Cratis AI corpus

The corpus is the canonical `.cratis/ai/` tree: `skills/`, `rules/`, `agents/`, `prompts/`, `hooks/`, `profile-catalog.json`, `manifest.json`, `mcp-servers.json` and generated `harnesses/<harness>/` adapters. Edit only canonical sources, never installed copies or generated adapters, which the next install or regeneration overwrites. Read the `authoring-skills` rule first (it holds the quality bar), then `profiles` and `ai-distribution`. Hook code and MCP server descriptors are out of scope.

## Default path

1. **Scope.** Compare the request with neighboring descriptions; extend the owning skill unless trigger, default, exclusion or done-condition differs. For a replacement or rewrite, read [Large rewrites](references/large-rewrites.md) first. Done when one sentence each names the request, nearest miss and observable success.
2. **Pin the release and verify against source.** For each product and SDK the piece teaches, find the latest stable published release and the tag it was built from (the highest-sorting tag can be stale). Read signatures with `git grep <symbol> <tag>` and `git show <tag>:<path>`, never in a working tree. Done when every claim to be written has tag-level evidence, kept in notes outside the skill; stop on a disputed claim until it is reconciled, and drop one that cannot be verified.
3. **Inventory.** List every public operation, attribute, option, mode, configuration key, diagnostic and failure behavior of that release per SDK, using [Skill anatomy](references/skill-anatomy.md), compared with samples and the previous corpus. Done when each row has a teaching destination or verified boundary; one SDK's silence is not evidence of a gap.
4. **Write `SKILL.md` and native references.** Use [Skill anatomy](references/skill-anatomy.md): a language-neutral main file, then a `references/<language>.md` per supported SDK. Done when the main file alone lets a reader choose the operation and open the right reference, and each SDK reference covers its catalog lines and states its gaps.
5. **Prove the examples.** Use a small example with illustrative names, never a shared fictional world. Drop an explicit argument only after confirming omission behaves identically. Done when the cheapest parser, compiler or probe has run and its result is in notes.
6. **Place and register.** Choose the piece type in [Corpus pieces](references/corpus-pieces.md): universal non-negotiables in `general.md`, file-specific invariants in scoped rules, recipes in skills, mechanical constraints in checks. Add the skill to `availableTargets` of every owning profile, including language-specific ones that composition would drop. Done when every new rule names its enforcement, and the Selection checks in the [checklist](references/checklist.md) show the piece, in both channels, for each intended audience and not an unrelated one.
7. **Gate and account for removals.** Regenerate adapters and run the checklist's static gate. For changed content, close the loss ledger in [Large rewrites](references/large-rewrites.md). Done when every command exits zero and every supported decision is reachable.
8. **Review.** Review as below. Run a held-out evaluation only when [Evaluation](references/evaluation.md) requires one; otherwise report behavior unverified. Done when no blocker is open and skill, references, registration and regenerated adapters are in one change awaiting approval.

## When to stop or hand off

- A disputed or unverifiable claim: stop and report it.
- Product or repository documentation: `cratis-engineering-docs-authoring`.
- Choosing which profiles a consumer repository installs: the `profiles` rule.

## References

- [Corpus pieces](references/corpus-pieces.md): read when choosing where a change belongs or writing frontmatter, a profile entry, an MCP tool name or a script; it also shows how each channel installs.
- [Skill anatomy](references/skill-anatomy.md): read when inventorying a release or writing the main file and SDK references.
- [Checklist](references/checklist.md): read before registering and before declaring done.
- [Evaluation](references/evaluation.md): read when a change is big or someone asks for model runs.
- [Large rewrites](references/large-rewrites.md): read for a replacement, split, merge, retirement or any change that removes content.

## Review a corpus piece

Never edit during a review; attach a proposed edit to each finding. Check routing against neighboring descriptions, every catalog line against the owning product's latest release, placement, reachability in both channels and the [checklist](references/checklist.md). Then attempt the task from the installed result alone. Write the report as the `review-reports` rule defines, with a Not examined line naming every evaluation run, install or check not performed. Use a reviewer from a different provider family than the writer's for a new skill, a changed default or a rewrite.
