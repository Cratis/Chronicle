<!-- cratis-ai-managed: skills/cratis-arc-testing-kotlin/references/jvm-scenario-variants.md -->
# Configure Chronicle and Java scenarios

## Chronicle integration without a kernel

Add the Chronicle starter (or `io.cratis:cratis`) alongside `arc-testing`.
Its `CommandScenarioExtender` is found through `ServiceLoader` and supplies
an in-memory event log automatically. `givenChronicle().events(id, event)`
establishes prior history; `chronicle().shouldHaveAppendedEvent(id, Event::class.java)`
checks the new append. Given events are excluded from `appendedEvents`.
Arrange `constraintViolation(...)` or `concurrencyViolation(...)` to reject an
append deterministically and assert `shouldHaveConstraintViolation(...)` or
`shouldHaveConcurrencyViolation(...)`. Rejected appends are not appended events.
This does not verify a real kernel constraint or storage integration.

## Java scenario bridges

Use the closeable `BlockingCommandScenario` over a configured scenario for
ordinary Java tests; configure pins, tenant resolution and Chronicle before
constructing the bridge. `ChronicleCommandScenarios` exposes Kotlin extensions
as Java statics. For asynchronous tests use `AsyncCommandScenario`,
`AsyncQueryScenario`, `AsyncObservableQueryScenario` and a `JavaAsyncScope`.
`usingExecutor` borrows an executor; `owningExecutorService` owns shutdown.
Scenarios borrow the scope; close the owner after the test.
`collectAsync` returns a `CompletionStage` with bounded collection. Timeout
cancels the stage; callback-based `collect` does not deliver timeout callbacks.
