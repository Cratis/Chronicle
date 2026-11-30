---
name: cratis-platform-prepare-release-pr
description: Use when a platform maintainer needs a release-note PR body and intent label, or must explain why a merged change is still pending in a release batch. Not for implementing the product change (use cratis-platform-contribute-change).
---
<!-- cratis-ai-managed: skills/cratis-platform-prepare-release-pr/SKILL.md -->

# Prepare the note a consumer will read

Inspect the diff against the target branch and the repository's publishing workflow. Identify the affected caller and what changes for them. Choose the intent using the [release label policy](../cratis-commits-and-pull-requests/references/pr-labels-and-release.md).

Write the PR body using the shared [description and issue-reference policy](../cratis-commits-and-pull-requests/references/pr-description.md). For example:

```markdown
## Fixed

- Empty author names now return a validation error instead of appearing to register successfully.
```

Preparing a note or label does not authorize a push, merge, dispatch or release. Leave a major for explicit human approval and human merge.

## A green Publish run did not publish the change

First check whether the workflow actually enables batching. When release-action batching is enabled:

1. Read the main-step log or the step summary's **Explanation**. Inspect `reason` and `pull-requests`; `nothing-pending` is different from `batched`. The post-step log also records the skip reason.
2. For an open window, match the intended PR to the pending list. Record the **oldest pending merge time** and the **window expiry**, both in UTC. For example, if the window expires at 16:00 UTC, check the next scheduled Publish after 16:00, not a presumed release at exactly 16:00. Verify a published release/tag and the relevant package or artifact before announcing availability.
3. If waiting is not acceptable, request an authorized manual Publish. In batch mode an empty version or `0.0.0` releases **all pending changes**, not just this fix. Check the entire pending set and obtain explicit human approval for a pending major. A hotfix merge run can fail against a pending major while a scheduled or unrelated merge run warns and leaves it pending. Don't edit the window, relabel another PR or dispatch a workflow just to clear the queue.

If batching isn't enabled, don't apply the empty-version batch procedure. Follow that repository's actual trigger and inspect its release outputs instead.

For a failed Publish run, use release-action recovery in `cratis-release-notes` (in `cratis/engineering/core`), including what to do when another commit claims the calculated tag. After a hook change, remind installed consumers to run `cratis ai update`.
