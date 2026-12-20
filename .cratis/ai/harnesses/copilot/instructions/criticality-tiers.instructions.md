---
applyTo: "**/.cratis/ai/rules/criticality-tiers.*"
paths:
  - "**/.cratis/ai/rules/criticality-tiers.*"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/criticality-tiers.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Criticality tiers

Classify the change by what its failure would cost, not by the repository's name, and scope gates and review by the tier.

- **Tier A, critical:** product runtime, authentication and credentials, data integrity and migrations, production deployment, and automation that can disrupt all CI. Require focused behavior and rejection specs, independent review and the security and product CI, and run full local gates for changed inputs and their dependencies.
- **Tier B, operational but bounded:** internal tools with limited, recoverable impact. Smoke- or regression-test meaningful behavior and review elevated permissions or broad impact; skip unrelated product gates, and score Code Health only for maintained code.
- **Tier C, disposable or advisory:** dashboards, reports, local helpers, samples, experiments, prose and style checks. Add no mandatory specs, review artifacts, Code Health work or full local gate; cosmetics are advisory.
- Escalate the affected part to Tier A with independent review when it touches credentials, secrets, authentication, authorization, workflow permissions, untrusted pull-request input (`pull_request_target`, `workflow_run`, forks), data exposure, trust boundaries or destructive actions. Critical subcomponents inherit Tier A, and an unknown critical dependency fails closed to the higher tier.
- Reuse a gate result only for unchanged inputs, add no unrelated legacy uplift or tier artifacts, and make an irrelevant required check report success or not-applicable, never pending.
- Keep at every tier: security and authorization checks, secret redaction, data integrity and migration checks, event schema compatibility, upcasting, replay and projection idempotency, published contract tests (public APIs, wire formats, generated proxies) and runner cost guards. Keep required product coverage until a validated narrower replacement exists.
