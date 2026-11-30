---
applyTo: ".github/workflows/**"
paths:
  - ".github/workflows/**"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/github-actions.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# GitHub Actions

Use **cratis-ci-pipeline-performance** for runner routing, scheduling, caching, required checks and publish queues; consult the [Infrastructure runner guide](https://github.com/Cratis/Infrastructure/blob/main/Documentation/deployment/github-runners.md) for current capacity. Use **cratis-engineering-ci-gates** to verify changes and watch the exact run.

- Stagger scheduled jobs by repository and remove schedules whose subject no longer exists. Bound every job with a timeout. Cancel superseded PR verification, never an in-progress publish or deploy. Preserve pending release work unless the next run safely subsumes it.
- Keep required checks reporting even when heavy jobs are irrelevant. Pin third-party actions by full SHA and grant least privilege per job. Do not route untrusted public PR work to self-hosted runners. Gate comment-triggered jobs before allocating a runner.
- Build and publish Arc against committed proxies in CI; disable generation with `-p:CratisProxiesSkip=true`. Use **cratis-arc-generate-proxies** for regeneration.
- Writeback automation verifies using the strictest consumer build configuration. Merge a moved branch and verify again before retrying push; never rewrite published history. Do not add skip tokens to PR titles or ordinary commits; a wrapper-only bootstrap exception requires both source CI verification and a successful canary with CI enabled.
- Use `no-release` for workflow-only and other non-release changes, and keep that label valid in release gates. Do not merge workflow changes while the active publish still needs to tag the previous commit. Verify the expected release exists for the exact commit; use **cratis-engineering-release-trains** for recovery.
