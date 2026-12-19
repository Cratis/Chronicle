---
name: cratis-arc-declare-command
description: Use when adding or changing the server contract and handler for one named state change. Not for calling an existing command (use cratis-arc-invoke-command).
compatibility: Requires an Arc backend; returning events requires its Chronicle integration.
---
<!-- cratis-ai-managed: skills/cratis-arc-declare-command/SKILL.md -->

# Declare a command

A model-bound command keeps a caller's input and the decision it requests in the slice that owns the change. Use a query instead if the caller only needs information. An exposed command has an execution route and a validation route; its declared input and response are the contract for proxy generation.

Read `references/<language>.md` for the project's SDK (`.csproj` → csharp, Node server `package.json` → typescript, `*.kt` → kotlin, `*.java` → java, `go.mod` → go, `mix.exs` → elixir, `pyproject.toml` → python); only the project's languages are installed.

## Default path

1. In an Arc host, declare one model-bound command in the owning slice. For example, “pause membership” takes an existing membership identity and a pause date. Names are illustrative. Put only caller-supplied data in the input; mark the target key rather than assuming its name identifies it.
2. Declare the access requirement and input rules. Supply dependencies to the handler from the server, not from the request. Prepare additional data only if the decision needs it.
3. Implement one handler. Perform the requested change through its owning service, or, for a Chronicle slice, return the fact for the integration to append. Do not both append and return it. Declare one client response shape if the caller needs a value.
4. Discover or register the declaration as required by the host. Check the generated contract for the expected route, fields and response. If absent, check registration and exposure before changing the handler. Submit through the pipeline (`cratis-arc-invoke-command` where installed); verify an accepted request changes state once and a refused one does not reach the handler.

## Runtime contract

On a bound request, Arc checks access and validation before invoking the decision. Validation alone does not prepare, handle or perform returned effects. It cannot guarantee that a later execution will succeed. Execution prepares any requested values, invokes the handler, then interprets its outcome. A server-consumed value is not client data; do not return a second unconsumed value. Use the result envelope to distinguish refusal from success without a payload. Do not call the handler directly to execute the command.

## Capability catalog

Use the project's reference for the supported forms. Use optional mechanisms only for the stated need.

- **Model-bound declaration:** Keep one request and handler together; register it before serving requests.
- **Input contract:** Declare serialized fields, requiredness, nullability, defaults and descriptions to match what callers may send.
- **Explicit offset:** Require a time-zone offset when an ambiguous timestamp would change the decision.
- **Dependencies:** Resolve collaborators at execution, not from body fields; use a custom argument resolver for a framework-supplied value.
- **Preparation:** Load values after validation, pass them to the decision or short-circuit; never perform writes here expecting rollback.
- **Command identity:** Mark the key for state lookup; supply a key provider or resolver for computed identity.
- **State lookup:** Request current state by key; specify another lookup key or optional state only when absence is meaningful.
- **Decision protection:** Protect reads whose freshness determines whether an event may commit; plain shared state is not a concurrency guard. See `cratis-chronicle-protect-decision`.
- **Event history:** when a rule is easier to state over the events of one source than over a read model, or several commands share rules over that history, decide from the stream's events or an aggregate root where the SDK reference offers one. The read model stays the default. The decision is guarded only against changes to the history it read; a competing write there rejects the command.
- **Generated argument:** Allocate a server-owned input per invocation; name a capture for reuse and opt out of guarded freshness only deliberately (C# only).
- **Response declaration:** Expose only the value the caller needs; use the SDK’s success form for work without a useful payload.
- **Updated view:** Do not return the read model the command affects. Return an identity or a value the decision produced; the caller reads the view through a query.
- **Return type:** For C#, "What `Handle` may return" in `references/csharp-return.md` is the guide to which return type fits and what refuses a command.
- **Composite outcome:** Combine effects and at most one response; use an explicit alternatives wrapper for mutually exclusive outcomes rather than returning an error-shaped success object.
- **Declaration faults:** an unresolvable dependency, a requested state lookup without a command key, or more than one unconsumed return value is a programming error. It surfaces as an execution fault, not as validation feedback; fix the declaration rather than catching it.
- **Refusal:** Return recognized validation feedback when the decision cannot proceed; put rules that should run on preflight in `cratis-arc-validate-command`.
- **Exception failures:** a failure raised as an exception, such as an unavailable dependency or a state that needs an operator, stays a failure. Where the SDK offers exception response mapping (C# today; `cratis-arc-host-application` where installed), give it a public status and constant error code; do not convert it into validation feedback or a successful result.
- **Policy gates:** Set availability, authorization and validation policy where required; keep access control separate from ordinary validation (`cratis-arc-authorize-request` where installed).
- **Event return:** Return one fact or a batch for Chronicle; check the SDK’s atomicity boundary before targeting multiple sources.
- **Event routing:** Select the source, source type, stream type and stream identity when defaults do not identify the history; supply explicit concurrency scopes when guarding that history.
- **Stream completion:** Return a completion for a non-default stream that must close. Completion follows event commit; if only completion failed, retry it without appending the facts again.
- **Event metadata:** Attach subject, tags or other supported metadata when the fact needs this context.
- **Audit exclusion:** Exclude sensitive input from recorded command causation; this is not authorization or encryption.
- **Operation return:** Return server-executed work when the decision should describe a side effect rather than perform it (`cratis-arc-declare-operation` where installed).
- **Response handler:** Register an interpreter for a returned type shared by commands; declare what tooling should treat as server-consumed.
- **Execution context:** Use invocation facts such as correlation and principal; add named values for cross-cutting data, never as proof of identity.
- **Filters and scopes:** Extend pipeline gates or bracket execution for infrastructure; authorization must produce an access verdict, not a generic filter failure.
- **Route naming:** Override a derived route or stabilize its name or namespace when moving a slice must not change its public contract.
- **Exposure:** Group endpoints, hide descriptions, or make a command protocol-only to remove its execution and validation HTTP routes as well as its proxy; hiding metadata is not an access check.
- **Explicit definition:** Supply an existing schema or descriptor when the conventional declaration cannot express the contract.
- **Action alternative:** Extend an existing action-based API only when a result envelope without model-bound handling is appropriate; opt out of wrapping for a native HTTP response.
