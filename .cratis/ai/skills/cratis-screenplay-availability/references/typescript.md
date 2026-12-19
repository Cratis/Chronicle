<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/typescript.md -->
# Availability in TypeScript

## Node server (Arc for TypeScript)

Arc for TypeScript (v1.10) enforces availability declared in code; nothing reads the model's `available` or `provide` lines for you, so carry them over by hand. Without the `availability` builder option everything is available.

- Turn it on with `availability: { audienceSource, suspensionSource, definition }` on `ArcApplication.createBuilder`. `definition` holds `audiences`, reusable `blocks`, namespace `scopes`, named `conditions` and `values` providers (the counterpart of `provide`). `InMemoryAvailability` serves as both sources in development and tests.
- Gate a part with `@available.audience(...)`, `@available.not(audience)`, `@available.block(name)`, `@available.when(path, operator, ...operands)` or `@available.all(...)`; stacked declarations all have to hold. Without decorators, pass `availability` to `defineCommand` or `defineQuery`.
- A refused part answers 403 with `authorizationFailureReason` `NotAvailable` or `Suspended`. A source that throws gives a retryable 503, never a denial.
- The host serves the `/.cratis/availability` observable query and `/.cratis/availability/model`; `application.server.availability.tree()` writes the availability tree for generated clients. There is no grant-all development switch: grant audiences through the source.

## Browser client (`@cratis/arc`, `@cratis/arc.react`)

A frontend over a host that enforces availability reads it from `/.cratis/availability`. The client APIs are in `@cratis/arc/availability` and `@cratis/arc.react/availability`. A `part` is the full name of a command or read model, or a generated proxy. Prefer the proxy generated from the owning host: an unknown part has no refusal entry, so these helpers can report it as available.

- `AvailabilityProvider` observes what is not available to the current context and keeps it live. Until the first answer arrives, nothing is reported as available; a failed update keeps the last successful answer.
- `useIsAvailable(part, args?)` returns a `PartAvailability` (`isAvailable`, `isKnown`, `reason`, `isNotAvailable`, `isSuspended`). Pass `args` for a gate that reads `arguments.<name>`.
- `RequireAvailable` shows its children only while `part` (with optional `args`) is available, with optional `whileLoading`, `unavailable` and `suspended` content.
- `useAvailableItems(items, partOf)` keeps the navigation items or screens whose part is available; an item without a part is always kept.
- `useAvailability()` returns the current `Availability` and re-renders when it changes.
- `askAvailability(part, args?)` asks once outside React. When the server could not decide, the answer is `PartAvailability.unknown`, not available.
- `ObserveAvailableParts` is the observable query itself, with optional `part` and `arguments`.
- `isNotAvailable(result)` and `isSuspended(result)` tell a refused command or query result apart by its reason.

Hiding is presentation; the server still refuses. Binding these to slices belongs to `cratis-arc-react-bind-slice`.
