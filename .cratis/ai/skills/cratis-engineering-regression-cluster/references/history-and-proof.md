<!-- cratis-ai-managed: skills/cratis-engineering-regression-cluster/references/history-and-proof.md -->
# Find distinct failures and replay a historical fix

## Finding occurrences

Search open and closed records in the repository that owns the surface. Follow links into other repositories if the surface crosses them. A PR can contain a distinct finding even if nothing in its title or description mentions it: use path history and linked work to find candidate PRs, and inspect their discussions, reviews and inline comments before taking the fewer-than-three exit.

| Operation | Use when |
|---|---|
| Search issues | `gh search issues "<terms>" --repo <owner/repo> --match title,body,comments --limit <n>` looks for filed failures across states. Use `--owner <org>` instead of `--repo` when the surface spans that organization. |
| Search pull requests | Use `gh search prs` with the same filters for PR-only fixes, reverts and re-lands. Search terms are a lead, not a substitute for reading relevant reviews. |
| Partition search | If results hit the requested limit, try a higher limit below the service ceiling or split the search. GitHub Search returns at most 1,000 results per query: split by repository or non-overlapping `created:` date ranges that cover the original scope, and split saturated partitions again. Deduplicate by record URL, then by occurrence. Failed, inaccessible or incomplete slices remain search gaps. |
| Check search completeness | Before relying on few results, use `gh api --method GET --paginate search/issues -f 'q=repo:<owner>/<repo> is:pr <terms> in:title,body,comments'` to see `total_count` and `incomplete_results` alongside the items. Use `is:issue` for issues. Split a slice if results are incomplete or hit the ceiling; retry failures, or report the gap. |
| Search path history | `git log --oneline -- <paths>` finds commits on the surface. `git log --oneline --follow -- <file>` follows a single renamed file. |
| Search commit messages | `git log --oneline -i --grep="<terms>"` finds fixes outside those paths. For reverts, `--grep="This reverts commit" --grep="^Revert"` matches either pattern; these are heuristics. Search re-land or reapply subjects and follow PR links separately. Check whether behavior actually recurred. |
| Commit to PR | `gh api --paginate repos/<owner>/<repo>/commits/<sha>/pulls` finds associated PRs. Confirm relevance to the surface from the landed changes and discussion; use PR and issue links too. |
| PR discussion | `gh api --paginate repos/<owner>/<repo>/issues/<pr>/comments` reads conversation comments for candidate PRs. Use the repository and number from the PR URL, not the contributor's fork. |
| PR reviews | `gh api --paginate repos/<owner>/<repo>/pulls/<pr>/reviews` reads submitted review summaries. |
| Inline findings | `gh api --paginate repos/<owner>/<repo>/pulls/<pr>/comments` reads line comments and replies. Read the finding even if outdated; link it as evidence rather than counting each reply. |

## Resolving the landed change

1. **Resolve the PR by full URL.** Use `gh issue view <issue-url> --json closedByPullRequestsReferences` for recorded closing PRs. Cross-repository PR numbers are not local numbers. Treat the list as a lead, not proof that no other PR is linked. If no closing link is visible or the closing PR merely tracks the work, follow issue and PR cross-references, search for the issue URL or qualified issue reference, and check path history for the actual fix. Confirm the PR and target repository by URL and what changed, not by a number or a closing link alone.
2. **Find the entire landed range.** From `gh pr view <pr-url> --json url,state,baseRefName,mergeCommit,commits`, take a merged PR's `mergeCommit.oid` as a landing anchor. Inspect its parents and the integration branch history in the target repository. For a merge commit, use its first parent as the before point. For a squash, use the single landed commit's parent. For a rebase, the anchor can be the *last* of several landed commits: match the PR changes against the landed commit sequence (rebased SHAs may differ), and use the parent of the first landed commit. Compare actual patches, not just SHA, author, subject or commit count. Do not assume a single parent means a squash. For a direct fix without a PR, establish the before and after commits from the affected path history and actual patch.
3. **Read the full patch.** `git diff --binary <before> <after>` shows the landed tree change, including changes made during integration. A stat cannot show the fix hunks. Identify which changes implement the fix, including necessary supporting changes, and separate them from unrelated edits and changes to the check itself. If the range or fix cannot be established confidently, do not guess; choose another occurrence or a planted violation.

## Replaying the fix

Use a clean detached worktree of the repository where the fix landed, outside the main checkout, at a revision containing the fix and the owning check (`git worktree add --detach <worktree> <revision>`). If the check is not committed, bring only its intended changes into the isolated worktree. Do not touch the active worktree, rewrite history or check out a studied repository just to investigate it.

Save the reviewed fix-only patch in the repository's ignored local work area. In the isolated worktree run `git apply --check --reverse <patch>` first. If it fails, stop: choose another instance or plant a known-bad case instead of forcing it. If it succeeds, run `git apply --reverse <patch>` and inspect the result: all causal changes are undone, the gate and any ratchet baseline are intact, and only the intended code changed. Run the gate and confirm it fails for the intended member. Restore the original change with `git apply <patch>`, verify that the reversal changes are gone, and rerun the same check for green. Record the before/after revisions, the two outcomes and any limits; a setup failure or an unrelated diagnostic is not proof.
