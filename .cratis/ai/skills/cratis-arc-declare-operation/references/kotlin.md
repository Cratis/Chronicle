<!-- cratis-ai-managed: skills/cratis-arc-declare-operation/references/kotlin.md -->
# Returned operations in Kotlin

Arc Kotlin does not run compensated provider operations returned by a command. There is no operation type to implement or runner to enable. If a seat hold must succeed before a reservation commits (names are illustrative), send the **reservation command** to a host that supports returned operations. That host must own both the hold and the deferred commit; calling it just for the hold does not enroll a separate Kotlin commit in its recovery decision.

## Not supported in this SDK

- **Declarations and invocation:** No execute/compensate callbacks, failure context, dependency preflight, singular operation, ordered operation batch or combined operation-and-response return. Returning a Kotlin object or collection does not schedule provider work.
- **Commit-aware recovery:** Kotlin has command execution scopes and Chronicle returned-event handling, but neither enrolls returned provider operations. There is no operation commit-participant contract, reversal on known noncommit, suppression on committed or uncertain outcomes, or shared compensation timeout. Do not substitute a handler `catch`: the handler can return before a scope fails during completion.
- **Diagnostics and testing:** No operation recovery summary, per-invocation outcomes, operation-specific pipeline assertions or declaration diagnostics. Verify provider execution and recovery in the host that owns the operation; test the Kotlin caller against that command's public result.
- **Modeled system abilities:** No operation-scoped ability invoker. If the operation requires this contract, put it on the C# host.

If the provider action can wait until after commit, keep the command in Kotlin: record a fact and process the committed fact idempotently (`cratis-chronicle-react-to-fact`). This changes the timing; delivery is not a prerequisite for the commit.
