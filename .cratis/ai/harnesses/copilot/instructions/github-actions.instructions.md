---
applyTo: ".github/workflows/**"
paths:
  - ".github/workflows/**"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/github-actions.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# GitHub Actions

- In a Cratis repository, call an existing shared Cratis workflow or action before writing a local job, and change the shared one rather than copying it, because copies drift.
- Give every job a timeout sized to its tier, because the six-hour default lets one hung job hold a shared runner. Keep required checks reporting when heavy jobs are skipped, and cancel superseded pull-request verification; never cancel an in-progress publish or deploy.
- Schedule at a repository-specific minute, never minute zero or a copied cron, because simultaneous bursts starve shared runners. Remove a schedule whose subject is gone, with the secrets only it needed.
- Pin third-party actions by full commit SHA and grant least privilege per job, because a moved tag runs unreviewed code with the job's token and secrets.
- Never run untrusted pull-request work on self-hosted runners, because fork code would then run inside the organization's infrastructure. Gate a comment-triggered job with a job-level `if` plus a sender-authorization check, because a step-level `if` runs after a runner is allocated.
- Gate publishing on the release action's `should-publish` output and fail when its reason is `no-label` or `error`. Label workflow-only and other non-release changes `no-release`.
- Build and publish Arc against committed proxies (`-p:CratisProxiesSkip=true`), because generation on the runner can publish proxies nobody reviewed.
- Do not merge a workflow change while an active publish still has to tag the previous commit, because `GITHUB_TOKEN` cannot tag a commit whose workflows differ from the default branch; recover with the publish workflow's `workflow_dispatch` from the current default branch.
- Watch the run by event and exact head SHA, and before claiming shipment verify that the release or tag exists and contains the commit, because a batched release need not tag that merge.
- In writeback automation, verify with the strictest consumer configuration, recover a rejected push by fetching and merging (never rebase or force), and never put skip tokens in titles or commits.

Runner routing, caching, scheduling and publish queues: `cratis-ci-pipeline-performance`. Verifying a change and watching its run: `cratis-engineering-ci-gates`. Both are in profile `cratis/engineering/core`.
