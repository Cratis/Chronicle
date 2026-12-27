---
name: cratis-arc-declare-operation
description: Use when an Arc command needs to perform provider work before commit and decide whether to reverse it on failure. Not for work triggered after commit (use cratis-chronicle-react-to-fact).
---
<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/SKILL.md -->

# Declare provider work before commit

A command operation is a server-only value returned by a command. The handler decides **what** to do; the pipeline owns **when** it runs and whether to attempt compensation. Use it when the decision is already made and the provider action must succeed before deferred business changes commit. An operation cannot supply a receipt to the decision, event or response. Where supported, the operation's `AfterCommit` hook runs in process and is not durable. For irreversible delivery or work that must survive a crash, react to a committed fact instead (`cratis-chronicle-react-to-fact`).

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. Start with a command on a host that supports returned operations. Choose a stable business identifier supplied with the command. For example, to hold a seat, the provider must be able to reserve by reservation ID and release **only that reservation**, even if it accepted the hold but lost the acknowledgement. Names are illustrative.
2. Return one immutable declaration carrying the identifier and seat. Give execution and compensation the provider dependency, not a live provider or mutable success flag stored on the declaration. Calling the handler alone should describe the reservation without making it.
3. Run the command through the real pipeline. On success, verify the hold and the intended commit. Then simulate a lost provider acknowledgement with a known noncommit: verify release by the same identifier, no later operation started, and the original failure still reached the caller. Test actual commit facts with the storage provider, not just a mocked handler.

## Capability catalog

- **Execute** — perform one provider action without returning more pipeline values. Honor forward cancellation; a throw or cancellation stops later entries, not necessarily the provider's effect.
- **Compensate** — declare the business reversal when one exists. On eligible failure Arc visits started operations in reverse order, including the invocation that threw. Never undo another request's work.
- **Failure context** — for a specialized reversal inspect invocation index, whether execution returned, whether this invocation failed, original failure phase and commit facts. A missing success acknowledgement is not evidence of no effect.
- **Dependencies** — supply execution and recovery services through the SDK's binding mechanism. Arc checks declarations and resolves dependencies before the first operation; failed preflight means nothing started.
- **Singular declaration** — return the operation itself when the caller needs no data. No operation means no invocation; avoid erasing the declared type into an arbitrary container.
- **Ordered batch** — use the explicit batch for several actions; membership is copied, empty means no work, null members are invalid. Ordinary collections are not operation batches. Compose flat declarations rather than dispatching nested commands from callbacks.
- **Combined return** — combine operations with server-handled values and at most one client response when needed. Controls and other returned effects are processed before sequential execution; operations are never client payloads.
- **Chronicle enrollment** — return events when the same decision records facts. Enrollment precedes operation execution; automatic transaction completion follows it. A known append rejection differs from an uncertain commit. Do not mix immediate writes into a reversal that assumes no persistence.
- **Execution scope** — for custom infrastructure classify noncommitting scopes explicitly and use at most one deferred business committer. Begin without committing; provide truthful observations before entry and after completion, including failure. Keep recovery dependencies alive until callbacks finish.
- **No commit participant / known noncommit** — on command failure attempt declared compensators for started work. This is not a transaction spanning arbitrary database or provider writes.
- **Committed** — suppress reversal even when another part of command completion failed. Correct a wrong committed business fact separately.
- **Unknown / mixed** — do not reverse automatically. Reconcile storage and provider state before taking action; no later retry is scheduled.
- **Compensation timeout** — configure a shared cooperative cleanup budget when the provider needs a different deadline. Recovery has its own cancellation lifetime; expiry can prevent remaining callbacks from starting, not forcibly undo a running call.
- **Recovery summary** — inspect backend status (not needed, completed, incomplete, suppressed or indeterminate) and counts of started, completed, compensated, failed and outstanding reversals. Completed means callbacks returned, not that retry is safe.
- **Invocation outcomes** — inspect index, type, execution completion, compensation state (not needed, completed, failed, unavailable, budget expired or suppressed) and cleanup failure. Preserve the original failure. These observations are not HTTP response fields.
- **Pipeline assertions** — test execution, compensation, no entry and indeterminate recovery using server observations. Validation-only calls and direct handler tests cannot prove these behaviors.
- **Declaration diagnostics** — where supplied, use build-time checks to catch invalid method shapes, bare operation collections and inaccessible generated invokers before deployment.
- **System abilities (C# only)** — when an operation invokes a modeled system ability, use the scoped ability interface and a host-provided invoker to carry inputs, causation and a phase-specific idempotency key. Keep business idempotency across separate requests; the invocation key is not a caller retry key.

No in-memory observation survives process loss. Neither a response delivery failure nor a client retry enrolls a reversal; diagnose using the command correlation and provider records rather than compensating in the caller.
