---
applyTo: "**/.cratis/**"
paths:
  - "**/.cratis/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/repository-ai-corpus.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Project-specific AI corpus

A repository adds its own rules and skills beside the installed corpus, in folders it owns. It never edits a file that came from a Cratis AI profile, because `cratis ai update` overwrites it and the write guard refuses it; the guard leaves exactly the paths below writable.

- **Rules.** Put repository-wide context in `.cratis/ai/rules/project.md` and scoped rules in `.cratis/ai/rules/project/<topic>.md`. Start a scoped rule with the corpus frontmatter (`applyTo` and matching `paths` globs naming the files it governs), then short imperatives with the reason beside each, so it loads only when those files are touched.
- **Skills.** Under `.cratis/ai`, put a skill in `skills/project-<area>-<task>/SKILL.md`, with the directory equal to the frontmatter `name`, a `description` that starts `Use when` and names the nearest alternative, and detail in `references/` that `SKILL.md` names. The prefix is reserved for the repository, so no installed skill ever collides with one. Claude Code and Pi read the linked skills folder and find it; for another harness, name the skill from `project.md`.
- **Gates.** Per-repository quality gate changes go in `.cratis/ai/quality-gates.project.json`.
- **Add, never replace.** A project rule or skill adds to the corpus and never contradicts it. To change what an installed rule or skill says, change it upstream in `Cratis/AI`, or record an accepted decision that names the rule it replaces; never copy it under a project skill name to edit it.
- **Keep it separate.** Do not list a project skill in `.cratis/ai.json` or the profile catalog, because both describe what the installer provides. Plans, notes and scratch belong in `.ai-work/`.
- **Check.** After adding one, run `cratis ai status`: it must still report no modified managed file, which shows nothing installed was touched.

Corpus authoring quality bar for a skill or rule: `authoring-skills` (the `cratis/engineering` profile).
