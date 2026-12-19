<!-- cratis-ai-managed: skills/cratis-screenplay-availability/references/kotlin.md -->
# Availability in Kotlin

Arc.Kotlin decides availability once the application declares an `AvailabilityOptions` bean; without it everything is available. Stage does not render a model's `available` or `provide` lines into Kotlin, so carry them over by hand.

- `AvailabilityOptions(definition = AvailabilityDefinition(blocks, scopes, parts, conditions, values), audienceSource, suspensionSource)`. `audiences` name the model's audiences, `blocks` its named blocks, `scopes` gate every part under a package, `parts` gate a command or query by fully qualified name, and `values` provide request-scoped values to conditions.
- Gate a command class with `@AvailableFor("Plus", "Admin")`, `@AvailableNot("Trial")` or `@AvailableWith("Paid")`; stacked declarations must all hold.
- `AudienceSource.grants(subject)` and `SuspensionSource.suspended()` are `suspend` functions; implement `AvailabilityChangeSource` too so open observers decide again at once. `InMemoryAvailability` implements all of them for tests and local work.
- A refused part answers 403 with `isAuthorized: false` and `authorizationFailureReason` `NotAvailable` or `Suspended`. A source that throws answers 503 with `isRetryable`, never a denial.
- `GET /.cratis/availability` is the observable query of what is not available to the caller. `availabilityService.tree()` writes the client availability tree next to the generated proxies.
