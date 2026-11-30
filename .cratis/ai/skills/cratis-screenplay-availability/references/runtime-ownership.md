<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/runtime-ownership.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Availability at runtime

## Server enforcement and runtime grants

Stage renders the model's gates and registers Showrunner GuestList as an audience source. Arc enforces the gates before authorization. For a handwritten Arc host, use `WithAvailability` and supply the real audience source. The engine is also available through `AddAvailability` outside ASP.NET. It resolves context values lazily, once per request; a lookup failure is an error, never a denial.

The caller's `$context.audiences` is the union of tenant, user and system grants. Grant or withdraw at the level that owns the decision; withdrawing one grant does not remove grants at other levels. A reaction runs with tenant and system audiences, never the user's. Its invoked command can still be refused. Persona `audience` lines are authoring metadata, not grants. Chronicle routing audiences and token `aud` claims are unrelated. Keep Box Office module entitlements separate; when a condition really needs an entitlement as input, provide a typed host value such as `provide entitlementActive Bool from host`.

## Screen elements

A screen route or element marker is a presentation check, not a security boundary. Keep the server-side availability and authorization on the command or query too. The rendered Stage application hides an unavailable element, can show a suspended placeholder, and can show an unauthorized action disabled with a reason. A bound element's own gate is checked with the screen's values and can only narrow the derived offer. Put it under a plain `action` or `data` directive; an element with nothing bound takes no gate. `PLAY1172` reports an element gate broader than the bound part. Stage refuses different gates on placements of the same artifact on one screen (`STAGE-ESM-079`).

The semantic screen report accepts `SemanticAvailabilityState` in `SemanticScreenAvailability.Evaluate` to consider supplied audiences and suspensions. It carries causes such as `NotAvailable`, `Suspended` and `NotAuthorized`; `when` conditions it cannot evaluate remain undecided. Without availability state, it does not decide availability gates. This is separate from model specifications, which run with every gate open.

Choose the rendered application to test screen gates: the live Stage Host publishes marker keys but does not register those gates end to end. Keep any screen-only gating out of the server security decision.

## Suspend or resume a part

An operator suspends or resumes a module, feature, slice or part for a tenant, user or the system. The events are `PartSuspended` and `PartResumed`. A suspension is checked before availability gates (and their provided values) and authorization. A parent suspension covers descendants; the latest decision at the same level and path wins, but a resume at one level cannot override a suspension at another. The server's `Suspended` reason is distinct from `NotAvailable`. Do not add an audience, flag or application command to model suspension.

## Provided values and target limits

- A `query` source has the form `query <Query> by <expression>, ...`; use a keyed snapshot query with the same result type. Check target limitations before relying on it. For Stage, use exactly one `$context` path for a primitive `Uuid` or `String` key. The render must include the slice declaring both the query and its read model. Stage rejects filters, composite keys, a performer, authorization or narrowing (`STAGE-ESM-075`). Choose an independently safe snapshot source; Stage rejects a protected query rather than bypassing its authorization. Arc gates the read model as a whole, so Stage refuses different gates on queries of the same read model (`STAGE-ESM-078`).
- When data must come from the host, supply the value behind `from host`. When it must come from code, attach `file <path>` or an inline code block instead of a `from` expression; the body receives `ProvideContext`. Stage verifies and compile-checks C# attachments. For a `from host` source in a rendered application, supply `IHostContextValues` from `Customizations/Program.cs`; the generated host starts with an empty provider. Host, file and inline sources are opaque to the reference evaluator: do not claim a model run proved their runtime decision.
- Attached command, query, rule, policy and provider bodies read `context.Values.<Name>` or `context.ValuesAs<T>()`. `ProvideContext.Values` holds the already-resolved dependencies that the provider reads. `RuleContext` has `CausedBy`, not `Identity`; do not route roles or claims through a provider to turn validation into authorization.
- Stage's gate renderer accepts comparisons against text, numbers and booleans, not comparisons between two context values (`STAGE-ESM-077`). Screenplay does not admit `contains` or `starts with` in availability conditions.
