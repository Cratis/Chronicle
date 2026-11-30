---
name: cratis-screenplay-availability
description: Use when a Screenplay part is offered only to certain tenants, users or system callers, or when a gate or attached body needs request-scoped context. Not for deciding who is authorized to act (use cratis-screenplay-model-interaction).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-screenplay-availability/SKILL.md -->

# Model availability and request-scoped context

Use `available for` where a package or rollout first changes what the application offers. Put the gate at the highest level where it applies to everything below it; membership is granted at runtime.

```screenplay excerpt
audience Plus
  description "Customers on the Plus package"

module Fleet
  feature Vessels
    available for Plus
```

Keep authorization separate: `policy` and `authorize` decide who may act; a command rule validates input. Availability is checked before authorization. A closed offer is `NotAvailable`, not an authorization denial. Never put role checks into availability or package checks into authorization. See [model interaction](../cratis-screenplay-model-interaction/SKILL.md) for policies.

## Choose a gate

- For an offer, use `available for Plus`. Combine audience names with `and`, `or` and parentheses. To close an offer only for callers with a granted audience, use `available for Plus and not Incident`; `not` applies to a single audience name and binds before `and` and `or`. Unknown never opens a gate, even under `not`.
- When the offer depends on a request value, use `available when $context.region == "Nordics"`. A condition has its own `and` and `or`.
- To reuse gates, put `for`, `when` and `with` lines under an `availability <Name>` and use `available with <Name>`. The lines all have to hold. `with` can combine named availabilities with `and`, `or` and parentheses; do not negate one or introduce a cycle.

Gates can live on modules, features, slices, commands, queries, and screens. Several `available` lines on a construct and all gates above it have to hold. A bound screen action or data element inherits the command or query's availability and authorization; write an element gate only to narrow it. For the supported elements, evaluation reasons, target limits and operator suspension, read [runtime ownership](references/runtime-ownership.md).

## Provide context at the level that knows its input

Declare `provide <name> <Type> from <source>` at application, module, feature or slice level. Use a literal or expression, a value supplied by `host`, or a keyed snapshot query (not observable) returning the declared type. Put a request-keyed query source at the slice: `$context.command.<key>` is command input, `$context.arguments.<key>` is query input. Use the nearest scope that knows which input it has.

```screenplay excerpt
slice StateView Vessels
  provide vessel Vessel optional from query VesselByKey by $context.arguments.vesselId
```

A nearer declaration can override the source, keeping the type. Built-in context names cannot be provided. Values resolve lazily, once per request. If a value is required, absence refuses the request; use `optional` when absence is expected. An optional absence is `null` in code and unknown to a gate; a lookup error fails the request, not the offer.

Read the [complete example](references/complete-example.md) when combining a shared availability with a provided value. See [runtime ownership](references/runtime-ownership.md) if a gate reads a host value, code or file, or if the renderer rejects it.

## Check the model and target separately

Compile the model root and resolve the findings described in [review checks](references/review-checks.md). Screenplay specifications run with everything available; they cannot prove a grant, refusal, or suspension. On the selected host, check the same operation with and without the audience, with an unresolved value and with a failed lookup when relevant. Check the server response as well as the UI. An operator suspension is runtime state; the model declares nothing for it. Projections and reactions keep running.
