---
applyTo: "**/*"
profile: cratis/engineering
audience: engineering
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/local-verification-and-delivery.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Verify locally, deliver once

CI is shared and finite: it confirms a change, it is not a feedback loop.

- Choose local gates by `criticality-tiers`: start with the narrowest check that could fail, reproduce relevant CI failures locally, and run the required wider suite once on the final state. Reuse a result only for unchanged inputs.
- Push and open a pull request only when the applicable checks pass for its inputs. Never open a draft, placeholder or WIP pull request, and treat no label or change type as exempt from required CI.
- Open one pull request per repository. As orchestrator, brief sub-agents to commit verified work to the shared branch and never push or open a pull request; verify the combination and open it yourself. Split only when the parts release independently or the user asks.
- Set exactly one release label in the creating command, because two or none stop the release. Use `no-release` when nothing a consumer compiles against, runs or observes changes. A `major` needs a human's explicit go-ahead and a human merge, because it breaks every consumer (per the pull request contract).
- Write the description as the release note, without first person, verification results or placeholders. Follow the pull request contract in `cratis-commits-and-pull-requests`; the check below enforces it.
- Check the body and label with `node .cratis/ai/hooks/scripts/cratis-check-pr.mjs` before creating or editing a pull request.

Commits and descriptions: `cratis-commits-and-pull-requests`. Release title, label and notes: `cratis-platform-prepare-release-pr`. Folding branches into the one train: `cratis-engineering-release-trains`.
