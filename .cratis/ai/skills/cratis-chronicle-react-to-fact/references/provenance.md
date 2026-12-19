<!-- cratis-ai-managed: skills/cratis-chronicle-react-to-fact/references/provenance.md -->
# Provenance

This skill uses ideas from the Eventmodelers Build-Kits skills by Martin Dilger and Nebulit GmbH (https://nebulit.de), with the explicit consent of Martin Dilger and Nebulit GmbH. The adapted material remains credited to them.

Source repository: https://github.com/Nebulit-GmbH/Eventmodelers-Build-Kits at commit `bfab031`. Skill paths are relative to `eventmodelers-cli/`.

| Source | Idea used | Where | Form |
|---|---|---|---|
| `stacks/classic` `build-automation` | A reaction must be idempotent: handling the same trigger again must not issue the command or repeat the effect a second time. | `SKILL.md`, Default path steps 2 and 4 | idea |
| `stacks/kurrent` `build-automation` and its `references/idempotent-dispatch-patterns.md` | When a follow-up command refuses because the work is already done, handle exactly that refusal and let every other failure fail the delivery. | `references/csharp-outputs.md`, the refusal branches of a returned command | idea |
| `stacks/modeling-kit` `prototype`; `stacks/classic` `build-automation` | A to-do read model holds the pending work of a process. The opening fact adds an item, and only a fact that ends the work removes it. | `SKILL.md`, the work-list read model in the process table | idea |

An earlier version of this corpus took the idempotency and repeated-input ideas from the same authors' agentic-engineer repository (https://github.com/Nebulit-GmbH/agentic-engineer, commit `07b0f30648d663cb588d7e2c7aa031af9dfc21f2`), under the same consent.

Not adopted: catching an exception as the already-done signal (Arc returns a refusal result instead), subscription groups, dead-letter queues, feature flags, and scheduled jobs as the trigger.
