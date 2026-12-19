<!-- cratis-ai-managed: skills/cratis-engineering-inherited-work/references/continue-inherited-work.md -->
# Continuing inherited work

Read this when the disposition is Continue, or Rework and the user asked you to build the rewrite. Take responsibility for finishing the goal, not for defending the existing implementation. Placeholders are the same as in `SKILL.md`.

## Take over

1. **Start from a verified SHA.** Use a fresh branch and worktree. On Continue, start at the source SHA so its original commits carry through unchanged, merge the pinned base and add fixes as separate commits. Resolve conflicts against the work's intent and the base's newer invariants. On Rework, start at the pinned base and reuse only what fits the replacement design. Continue in place or stack on the contributor's branch only when asked. When folding several sources or restoring earlier commits, use `cratis-engineering-consolidation-guard`.
2. **Take someone's uncommitted work only with permission.** If changes exist only in another worktree, ask first. Carry authorized changes as their own credited commit and leave the other worktree untouched.
3. **Reconcile reviews.** For each thread ID, open or resolved, record fixed, still open or no longer applicable, with a commit or reason. Outdated is not fixed. Use `cratis-engineering-review-rounds` for the delta rather than restarting the entire review.
4. **Refresh and verify.** Follow Final refresh below, then reproduce the original failure, run `cratis-engineering-ci-gates` and exercise the realistic workflow. A handoff, an old green check or a mocked pass is not evidence for the current result. Record the input SHAs, commands and outcomes; mark what stays unverified.
5. **Keep the issue truthful.** Claim, post meaningful events as new comments and close only as authorized, following `cratis-engineering-issue-hygiene`; never edit existing issue text. Record the state with `cratis-session-handoff` when the work will continue elsewhere.

## Final refresh

Repeat the pinned fetches for the target base and the source (PR head ref or exact source branch ref). For an explicitly fixed recorded commit only the base can move. If the source is missing or inaccessible, or the PR was retargeted, stop before delivery until the intended inputs are confirmed. Review new conversation, thread and issue evidence even when the code SHA is unchanged.

- **Continue:** merge a normally advancing base or source only after reading its delta and confirming Continue still fits. For a rewritten source, compare the old and new series and integrate only the intended differences as new commits; merging both histories can duplicate changes or undo the rewrite. If the base was rewritten, reassess with the owner rather than merging possibly withdrawn history.
- **Rework:** never merge the source. Read advances or rewrites for intent, then selectively incorporate useful changes with credit. If the base moved, start from the new pinned base in a fresh worktree and carry over only the intended rewrite changes.

Run affected checks again after any reconciliation and the required final gates on the final result. Recheck source, base and tested HEAD before reporting and again before each publication step. If any moved, stop and repeat the reconciliation and gates for the new inputs; do not merge after the final checks. If reporting only, reassess the disposition on the new SHAs or report it as limited to the recorded snapshot.

## Preserve contributor credit

- **Keep the original commits on Continue.** Merging preserves their commit IDs, authors and existing co-author trailers; a squash or rebase does not preserve the original commit objects.
- **Add a trailer where their work enters your commit.** A commit that carries their uncommitted, unpushed or reimplemented work gets `Co-authored-by: <name> <email>` as a trailer.
- **Use verified identities.** Take the name and email from their own commits or an address they confirm, including a verified GitHub no-reply address. Never guess. Model attribution does not replace human credit.
- **Credit them where reviewers and readers see it.** Where the pull request description is not published as release notes, credit the original contributors in it and link the original pull request with an absolute URL. Where it is published as release notes, the description policy rejects co-author lines and wording about what the pull request replaces or builds on (`cratis-commits-and-pull-requests`): post the credit and link in a pull request comment when authorized, otherwise report the proposed credit.
- **Ask before a squash.** If the delivery path forces a squash, say so before it happens and ask; do not choose it silently.

## Delivery

An implementation request alone is not permission to publish. A request to ship, merge or release authorizes the train PR below; a push-only request authorizes the push, so stop after verifying the pushed SHA. Hand the locally verified item to `cratis-engineering-release-trains`; verify the assembled candidate before any push. Prepare its title, exactly one release label and body with `cratis-platform-prepare-release-pr`. Store the body file as an ignored local work artifact; check that file and label using the recipe in the skill and require exit 0. Keep unverified inputs local. Never use a draft to obtain CI; any separate prerelease publication needs explicit authorization.

- **Same repository:** point `<push-remote>` at the writable target repository and use `<ship-branch>` as `<ship-head>`.
- **Personal fork:** point `<push-remote>` at the writable fork, keep `-R <target-repo>` and `--base <base>` aimed upstream, and use `<fork-owner>:<ship-branch>` as `<ship-head>`. `gh pr create` does not support an organization as the qualified head owner. Confirm before pushing that the release label exists and the publishing actor can apply it in the target repository; fork write access alone is not enough. If permissions or the head form are unsupported, hand the verified branch to an authorized publisher rather than opening an unlabeled or duplicate PR.
- **In place, only if explicitly requested:** confirm write permission for the contributor's exact repository and ref and that pushing will not trigger unauthorized publication. `maintainerCanModify` permits eligible maintainers to edit, but does not establish your access. Push normally, never force, and do not open a second PR. If the remote rejects the push or moves, stop and recheck.

After pushing, confirm the published branch points at the tested candidate SHA and the source and base still match before opening the train PR. For an authorized in-place push, the expected source tip afterward is the tested SHA just pushed. Check the actual target PR and label afterward. The CLI creates the PR and applies the label in separate requests; if it reports an error, check whether the PR already exists before any retry.

## Done when

- On Continue, `git merge-base --is-ancestor <original-head-sha> HEAD` exits 0; on Rework, reused work has credit, with no original-head ancestry requirement.
- Each claimed result has a fresh command and outcome or is listed as UNVERIFIED. Publication requires the final checks to pass.
- Each review thread has a status and commit or reason; any inaccessible evidence is reported, not assumed complete.
- The latest observed source and base match the reconciled SHAs, or the report calls out the movement or missing ref and delivery is blocked.
- Credit is recorded locally and, when published and authorized, appears in the description or a PR comment as appropriate.
