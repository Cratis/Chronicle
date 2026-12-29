<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/runtime-ownership.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Availability at runtime

## Contents

- Who enforces what
- Grants and their levels
- Results a host returns
- Screens and screen elements
- Suspend or resume a part
- Inspect and switch availability while developing
- Provided values and Stage limits

## Who enforces what

- **Arc** owns the availability engine. It decides each model-bound command and query request, observable queries included, at the request boundary. The order is: suspension first, then the gates from module down to the construct, then `authorize`, then validation. A context value is resolved lazily, at most once per request. A lookup failure is an error, never a denial, and so, on a C# host, is a required value absent while a gate is decided. Gates and providers read the request's input as `arguments`, for a command as well as a query; an Arc host has no `command` value.
- **Stage** renders the model's gates and provided values. It registers Showrunner GuestList as the source of audience grants and of suspensions. For the wiring in a rendered application, see Rendered application wiring in your language reference.
- **A hand-written Arc host** registers the engine and its grant and suspension sources itself. That wiring belongs to `cratis-arc-host-application`.
- **The event flow is not gated.** Events, projections, observers and reactors keep running while a part is closed, so reopening a part needs no replay. A reaction can `produce` into a closed slice without refusal. A command that the reaction `invokes` is checked like any other request and can be refused. A refusal never undoes earlier commits.
- **MCP tools.** On an Arc host that exposes commands and queries as MCP tools, a closed or suspended tool is left out of the listing. The listing decides without invocation arguments; a call uses its own input. Report the call's actual pipeline reason, `NotAvailable` or `Suspended`. If the decision fails while listing tools, the tool stays listed; if it fails during a call, the call returns a retryable error.

## Grants and their levels

- The caller's `$context.audiences` is the union of the tenant's, the user's and the system's grants. Grant or withdraw at the level that owns the decision. A withdrawal at one level leaves the grants at other levels in place.
- GuestList's public events `AudienceGranted` and `AudienceWithdrawn` carry the audience in their `Audience` field. For one subject, level and audience, the newest operator decision by decision time wins, not the latest event to arrive.
- A reaction runs with the tenant's and the system's audiences, never a user's.
- Persona `audience` lines are authoring metadata, not grants.
- Chronicle's event routing audience and a token's `aud` claim are unrelated to Screenplay audiences.
- Keep Box Office module entitlements in Box Office. When a condition really needs an entitlement as input, provide a typed host value such as `provide entitlementActive Bool from host`.

## Results a host returns

Test the reason as well as the status. The result field names are in your language reference under Refusal results.

| Situation | Result |
| --- | --- |
| Closed or undecided offer, an absent `optional` value included | `403`, not authorized, reason `NotAvailable` |
| Operator suspension | `403`, not authorized, reason `Suspended` |
| Failed lookup, provider error, throwing body, or (C# host) a required value absent while a gate is decided | `503`, retryable, still authorized |

Treating a transient outage as a closed offer would hide an incident. A client retries the `503` and never reads it as a refusal.

## Screens and screen elements

Hiding a screen or an element is a client convenience, not a security boundary. Keep the server-side availability and authorization on the command or query.

- **Gated screen.** The rendered client hides the screen's navigation entry and refuses its route. It also hides the entry while the first decision is pending and when no decision has been made. A suspended screen answers its route with a short "Back soon" message.
- **Bound elements.** An action or form whose command is not available is not rendered. A data element whose read model is not available is not rendered either. When the command or read model is suspended, a "Back soon" message takes the element's place. An action the caller may not use stays visible, disabled, with the reason the server gave.
- **Element gates.** An element with its own gate is asked about with the values the screen shows. Nothing is shown while the answer is pending, and a failed answer keeps the element closed. A gate goes only under a plain command `action` or a `data` element, and it can only narrow the bound part (`PLAY1172`). Stage refuses different gates on placements of the same command or query on one screen (`STAGE-ESM-079`).
- **Per-slice client checks.** Clients decide per slice. A part gated alone inside a slice with other parts hides the whole slice from slice-based client checks. The server still enforces each part exactly.
- **Where to test.** Test screen gates in the rendered application. The live Stage Host publishes the screen marker keys but does not register their gates, so it does not support screen availability end to end.
- **Client code.** Binding availability in React components belongs to `cratis-arc-react-bind-slice`.

## Suspend or resume a part

An operator suspends or resumes a module, feature, slice or part for a tenant, a user or the system. The events are `PartSuspended` and `PartResumed`.

- A suspension is checked before the gates, their provided values and authorization.
- A suspension of a parent covers everything beneath it.
- At the same level and path, the latest decision wins. A resume at one level cannot override a suspension at another.
- The server answers with `Suspended`, distinct from `NotAvailable`.
- Do not model a suspension as an audience, a flag or an application command, and do not use Box Office's `TenantSuspended` event for it.

## Inspect and switch availability while developing

- **Ask what is unavailable.** `/.cratis/availability` is an observable query that lists the parts not available to the current caller, each with its reason. It emits again whenever the decision changes. Ask about one part by passing `part` (the full name of its command or read model type) and `arguments` (a JSON object for a gate that reads `$context.arguments.<name>`). An empty list means available only when the host knows that part: an unknown or misspelled name also returns an empty list. Take the part name from a generated proxy for the owning host, or confirm it against that host's command or read model contract, before reading an empty answer as available. It is not a roster of the registered parts.
- **Model and overrides.** `GET /.cratis/availability/model` is a discovery endpoint (anonymous in `Development`, otherwise behind the host's discovery authentication). It reports the declared audiences, plus the availabilities, gates, context values and personas when the host has the model's manifest, and the overrides of the current request.
  - There is no host-wide override route. A caller sends its own overrides with every request in the `x-cratis-availability-overrides` header, encoded against the model this endpoint reports; tools such as Lens do this. The host accepts them as sent only on a development host, and elsewhere only inside a rehearsal that declares `overrides` (see [Rehearsals](rehearsals.md)).
  - An enabled audience is held by the caller, and an enabled path is available whatever its gates say. A path covers everything beneath it. Disabled wins over enabled.
- **Grant every declared audience.** The C# engine's grant-all switch (other SDKs have none) gives every request every declared audience. It is allowed only in those same environments, and the host refuses to start with it anywhere else. C# and Elixir hosts ignore a grant for an undeclared audience; others match it. See Development switch in the C# reference.

## Provided values and Stage limits

- **Query source.** Use a keyed snapshot query with the same result type. Stage accepts a query only when it meets all of these conditions:
  - It is keyed by exactly one `$context` value, of type `Uuid` or `String`. Screenplay accepts `from query <Query>` without `by` for a query that takes no key, but Stage refuses it.
  - A command's key is `$context.arguments.<property>`; `$context.command.<property>` is never supplied and Stage does not flag it.
  - It has no filters, composite key, performer, authorization or narrowing.
  - It is declared with its read model, in a slice the render selects.

  Otherwise Stage refuses the query (`STAGE-ESM-075`). A protected query is refused rather than read in process, because an in-process read would bypass the query's authorization.
- **Gates of one read model.** Arc gates a read model as a whole, so Stage refuses different gates on queries of the same read model (`STAGE-ESM-078`).
- **Condition limits.** Stage's gate renderer accepts comparisons against text, numbers and Booleans. It refuses a comparison between two `$context` values (`STAGE-ESM-077`). Screenplay itself refuses `contains` and `starts with` in an availability condition.
- **Value types.** Stage renders a provided value only as a read model, a `Uuid`, a `String`, a number or a Boolean. It refuses a collection, a concept or a composite type (`STAGE-ESM-076`).
- **Host values.** The rendered host starts with no host values, so every `from host` value is absent until you supply it. See Host-supplied values in your language reference.
- **Code values.** A code or `file` source carries an implementation attachment that Stage compiles. See Code-provided values in your language reference. Host, code and `file` sources are opaque to the reference evaluator, so a model run never proves their runtime decision.
- **Handlers.** A rendered command handler cannot read provided values. See Reading provided values in other bodies in your language reference.
