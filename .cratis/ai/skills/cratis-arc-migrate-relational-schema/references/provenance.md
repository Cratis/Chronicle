<!-- cratis-ai-managed: skills/cratis-arc-migrate-relational-schema/references/provenance.md -->
# Provenance

This skill uses an idea from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `stacks/classic` `build-state-change` and `learn-architecture` | Schema changes go through the codebase's migration mechanism, and migrations are append-only: add a new one, never edit an existing one. | `SKILL.md`, the rule that an applied or shared migration is immutable | idea |

Not adopted: everything else in those skills. The reason given here (the tool matches a migration's identifier against each database's history) and the exception for a migration that exists only on one machine are this skill's own.
