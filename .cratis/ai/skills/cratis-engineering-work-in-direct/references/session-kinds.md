<!-- cratis-ai-managed: skills/cratis-engineering-work-in-direct/references/session-kinds.md -->
# What each session kind may do

## Contents

- Every session
- Worker
- Registered session
- Interactive session

Read the section for the session kind identified in the default path.

## Every session

- Git is local only: commit, merge, diff, log, show and branch. No fetch, pull, push or listing of remote refs, and no `gh` or provider API.
- No session approves anything. Where a change needs approval, the tool returns a link for a person to follow in Direct.
- No session opens or merges the pull request, closes an issue or waives verification.

## Worker

Direct started the session with a dispatch prompt. The checkout is already on the work branch, every other branch the work needs is already fetched, and the session holds no provider credential.

- Follow the dispatch: it carries the issues, their instructions and the tools and addresses to use.
- Commit in logical units and finish. Direct pushes the branch and opens or updates the pull request from what was committed, so keep commit messages and the final summary accurate.
- Read or change the pull request only through a tool the dispatch names.
- Never create an issue. Report a defect found on the way in the form the dispatch gives for proposing issues.

## Registered session

A person registered a local session in Direct and a trusted adapter claimed the work.

**Before starting**

- Start only after the adapter confirms a successful `direct_work_heartbeat` that followed the claim. A claim alone is not enough: a retried claim can return a lease that is close to expiry, and only a successful heartbeat gives a deadline to rely on. If the adapter cannot confirm it, do not start; tell the person.
- The adapter owns the claim, its heartbeats and its release, and makes those calls in the organization the session was registered in. Do not assume the sign-in selects that organization.
- Never ask for, read, print or store the registration proof, the receiver key, a signature or the MCP sign-in. They must not reach the model, a transcript, a log, an argument or an environment variable.

**While working**

- Work only while the claim is live. When the adapter gave the session the work handle, claim ID and epoch, report progress and artifacts with `direct_work_report`; otherwise the adapter reports. A report does not renew the claim.
- Commit locally. Do not fetch or push, even when the person asks the session to: hand the branch to the adapter or the person and say which commits it holds.
- A claim records the session's outcome, not a merged pull request.

**Stop at once** when the adapter or a claim tool reports `lease-lost`, `stale-epoch`, `cancelled`, `not-found`, `invalid-state`, `unauthorized`, `forbidden`, `insufficient_scope` or a code you do not recognize, or when the adapter can no longer confirm the claim is live. Authority does not come back: do not re-claim, reconnect, heartbeat, report, release or continue locally.

## Interactive session

A person works with a client they signed in to Direct from a browser.

**May**

- Read issues, journeys, gates and evidence.
- File, comment on and label issues the person asked about, and set assignees on them with `direct_issue_update`.
- Close or reopen an issue with `direct_issue_close` or `direct_issue_reopen` only when the person's own journey delivered it and Direct shows it published or exempted and verified or waived, or it is a verified duplicate or obsolete; comment the reason first. A merged pull request with the issue still open is expected.
- Put a question in the person's Direct Inbox with `direct_question_ask` when it must outlive the conversation.
- Answer a waiting question (`direct_question_answer`) or supply a gate explanation (`direct_gate_explain`), only with the answer or reason the person gave, because both are recorded as the person's own. A submitted explanation is not a pass; read `direct_gate_latest` for the outcome.
- Ask Direct to start governed work with `direct_journey_start`, only when the person asks for that. When the request exceeds what the person may admit, nothing starts and the tool returns a link for an eligible person to approve.

**May not**

- Claim work. `direct_work_claim`, `direct_work_heartbeat`, `direct_work_release` and `direct_work_report` need a one-time proof or a live claim, which signing in does not provide. Seeing them listed is not an offer of work.
- Deliver. The default for an implementation request is to hand the work to Direct: start the journey, or tell the person to start it in Direct. Make local edits only when the person explicitly wants them made in this session; then commit locally and hand the branch to the person without fetching, pushing or opening a pull request.
- Edit an issue's title, body or comments: issues are append-only.
- Record a release or exempt one (`direct_release_record`, `direct_release_exempt`): release evidence and exemptions are the person's attestation.
