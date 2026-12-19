<!-- cratis-ai-managed: skills/cratis-specifications-exercise-backend/references/kotlin.md -->
# Exercise a Kotlin backend

## Contents

- Setup
- Default path
- Command scenario
- Command result assertions
- Appended events
- Seeding before the act
- Query scenario
- Event scenario
- Read-model scenario
- Reactor scenario
- Running kernel and HTTP host
- Not supported in this SDK
- Gotchas

Names in the examples are illustrative.

## Setup

For Arc JVM in-process command and query pipeline setup, use `cratis-arc-testing-kotlin` (where installed). Use this reference for Chronicle-specific assertions and real-store or HTTP integration.

- Arc pipeline specs: `io.cratis:arc-testing` on the test classpath. Scenarios run the real command, query and observable-query pipelines in process. They do not start Spring Boot.
- Arc commands that append to Chronicle: the application already depends on `io.cratis:arc-chronicle-spring-boot-starter`. With `arc-testing` on the test classpath, that starter registers its scenario extender through `ServiceLoader`, so every `CommandScenario` gets an in-memory Chronicle event log. No kernel is needed.
- Chronicle append and reducer specs without Arc: `io.cratis:chronicle-testing` on the test classpath. Use the package `io.cratis.chronicle.testing`.
- Scenarios take the module that KSP generates: `io.cratis.arc.generated.<ModuleName>ArcArtifactModule`, named by the `arc.moduleName` KSP option. Construct it with `<ModuleName>ArcArtifactModule()`.
- `execute`, `validate`, `perform`, `collect`, `given` and `fold` all suspend. Write each test as `fun ...(): Unit = runBlocking { ... }`. Declare `: Unit` explicitly. Otherwise the test returns the value of its last expression, and JUnit does not run a non-void test method.
- Assertions throw `AssertionError` with a readable summary of the result, so they work with any test framework.

## Default path

```kotlin
@EventType
data class SeatReserved(val seat: String)

@Command
data class ReserveSeat(@CommandKey val showId: String, val seat: String) {
    fun handle(show: ShowSeating): SeatReserved = SeatReserved(seat)
}

class ReserveSeatTests {
    private val module = BoxOfficeArcArtifactModule()

    @Test
    fun `reserves a free seat`(): Unit = runBlocking {
        val scenario = CommandScenario(module, ReserveSeat::class.java)
            .withReadModelForKey(ShowSeating::class.java, "show-1", ShowSeating(free = listOf("A1")))

        scenario.execute(ReserveSeat("show-1", "A1"))
            .shouldSucceed()
            .shouldHaveNoResponse()

        val event = scenario.chronicle().shouldHaveAppendedEvent("show-1", SeatReserved::class.java)
        assertEquals(SeatReserved("A1"), event)
    }
}
```

The imports are `io.cratis.arc.testing.CommandScenario` and `io.cratis.arc.chronicle.chronicle`. There is nothing to dispose: create a new scenario for each test.

## Command scenario

- `CommandScenario(module, Cmd::class.java)` is the default. It also discovers `ServiceLoader` extenders, including Chronicle. `CommandScenario(handler: CommandHandler)` runs one manual handler and is for framework tests only.
- Services:
  - `addService<T>(service)` or `addService(type, service)` adds a dependency that a handler or query takes from services.
  - `withServices(ScenarioServiceResolver)` replaces all services. Build one with `ScenarioServiceResolver.builder().put<T>(x).build()`.
  - Spring beans are not discovered. Register every dependency explicitly.
- Validators:
  - The module's generated fluent validators run automatically.
  - Add a `CommandValidator` with `addValidator(...)`. This includes a `@Component` validator.
  - Use `addConceptValidator`, `addModelValidator` and `addConceptExclusion` for the matching kinds of validator or exclusion.
- `execute(cmd)` runs the full pipeline once and returns `CommandScenarioResult<Any?>`.
- `validate(cmd)` runs the same filters (authorization and validation) without invoking the handler or scopes.
- Caller:
  - `withPrincipal(ArcPrincipal(name = "dana", isAuthenticated = true, roles = setOf("Dispatcher")))` sets the caller. The principal also takes `id`, `authenticationScheme` and `claims` (`IdentityClaim`).
  - The default caller is `ArcPrincipal.anonymous()`, which is unauthenticated.
  - For `@Authorize(policy = "...")`, register the policy: `addPolicy("Approvers") { p -> if (p.isInRole("Approver")) AuthorizationResult.success() else AuthorizationResult.failure("Approvers only.") }`.
- Tenant:
  - `withTenant(tenantId, tenantNamespace = tenantId)` sets the tenant. With no call, there is no tenant.
  - To test resolution, use `withTenantResolution(resolver, context, tenantNamespace?)`. For example: `withTenantResolution(HeaderTenantIdResolver(), TenantResolutionContext(headers = mapOf("X-Cratis-Tenant-Id" to "tenant-one")))`. The resolved id becomes the namespace.
- Read models:
  - `withReadModel(type, model)` pins a read model for any key.
  - `withReadModelForKey(type, key, model)` pins it for one command key only. Every other key resolves to absence, which proves that the command carries the right key. Concept wrappers are unwrapped before keys are compared.
  - Pass `null` to pin deliberate absence. A required parameter then fails with `dependencyUnavailable`, and a nullable parameter receives `null`.
  - Each read-model type can be pinned only once, either without a key or per key.
  - Both functions have reified forms: `withReadModel<T>(m)` and `withReadModelForKey<T>(key, m)`.
- `withSerializationRoundTrip(false)` turns off the default JSON round trip. Do this only when the test deliberately bypasses the wire. With the round trip on, the scenario also restores the concrete types of registered derived types.
- `withCorrelationId(uuid)` fixes the correlation id. The default is a random id.
- `withAllowedValidationSeverity(severity?)` sets the highest severity that does not block. By default only errors block. A command that treats warnings as errors defaults to `Information`. Passing `null` restores error-only blocking.
- `withExposedExceptionDetails(false)` proves that exception messages are hidden. The scenario default is `true`, so `shouldHaveExceptionMessage` works.
- Framework extension points:
  - `addFilter`, `addScope`, `addResponseHandler`, `addContextValuesProvider`, `addReadModelResolver`.
  - `addExtension(extender)` adds an extender. `extension<T>()` gets one back.

## Command result assertions

`CommandScenarioResult` assertions chain. The raw value is `result.result` (`CommandResult`).

- `shouldSucceed()` / `shouldFail()` assert the overall outcome. Prefer a specific assertion.
- `shouldBeAuthorized()` / `shouldBeUnauthorized()` assert the authorization stage. `shouldBeAuthorized().shouldBeInvalid()` states that authorization passed and validation refused.
- `shouldBeValid()` asserts that there is no validation feedback of any severity.
- `shouldBeInvalid()` asserts that validation ran and refused. It fails when every validation result is `dependencyUnavailable`, which usually means a forgotten read model.
- `shouldHaveValidation(member = "seat", message = "taken", reason = ValidationResultReasons.RULE)` returns the matching `ValidationResult`. Every argument is optional. `message` matches as a substring.
  - Other reasons in `io.cratis.arc.results.ValidationResultReasons`: `CONSTRAINT_VIOLATION`, `CONCURRENCY_VIOLATION`, `VALIDATOR_FAILED`, `DEPENDENCY_UNAVAILABLE`, `MALFORMED_REQUEST`.
  - Assert a missing dependency explicitly with `shouldHaveValidation(reason = ValidationResultReasons.DEPENDENCY_UNAVAILABLE)`.
- `shouldHaveConstraintViolation(constraintId)` / `shouldHaveConcurrencyViolation(eventSourceId?)` come from `io.cratis.arc.chronicle` and assert append refusals. See Seeding before the act.
- `shouldHaveErrors()` / `shouldHaveNoErrors()` assert whether exception messages were retained. `shouldHaveExceptionMessage(text)` matches a substring.
- `shouldHaveResponse(Type::class.java)` returns the typed response. `shouldHaveNoResponse()` asserts that there is none.
- `summary()` returns readable text for the whole outcome.

## Appended events

Call these on `scenario.chronicle()`. Given events are excluded, but appends accumulate across executions. Execute once per scenario so earlier appends cannot satisfy the current assertion.

- `shouldHaveAppendedEvent(eventSourceId, Type::class.java)` returns the event. It requires exactly one match for that source.
  - `shouldHaveAppendedEvent(Type::class.java)` and `shouldHaveAppendedEvent<T>()` match the type for any source.
  - `shouldHaveAppendedEvent<T>(eventSourceId)` is the reified form.
  - Compare values with ordinary equality on the returned event.
- `shouldHaveAppendedEvents(count)` checks the total count.
- `shouldHaveNoAppendedEvents()` asserts that nothing was appended. Use it with every refusal.
- `appendedEvents: List<ChronicleScenarioEvent>` gives `eventSourceId`, `event` and `sequenceNumber`. Use it to check order, several events of one type, or positions.

## Seeding before the act

- Events: `scenario.givenChronicle().forEventSource("show-1").events(ShowScheduled(...)).and()`, or `.events("show-1", e1, e2)`.
  - These events form ordered history: they take sequence numbers and the log can read them.
  - They do not build read models. Pin each read model the command injects (see Command scenario).
  - Given events land in the default namespace.
- Simulated refusal makes the next append fail:
  - `givenChronicle().constraintViolation(constraintId, message, details = emptyMap())`. Assert with `shouldHaveConstraintViolation(constraintId)`.
  - `givenChronicle().concurrencyViolation(eventSourceId, expectedSequenceNumber, actualSequenceNumber)`. Assert with `shouldHaveConcurrencyViolation(eventSourceId)`.
  - A rejected append is not recorded in `appendedEvents`.
- Without a queued refusal, every append succeeds. The scenario log enforces no constraints and checks no concurrency scopes.

## Query scenario

- Create one-shot queries with `QueryScenario<TaskView>(module, FullyQualifiedQueryName("com.example.TaskView.byId"))`. The name is `<read model qualified name>.<function name>`. To find a performer, use `module.queryPerformers.single { it.fullyQualifiedName.value.endsWith(".byId") }` and pass it to `QueryScenario<T>(performer)`.
- `perform(arguments = mapOf("id" to "task-1"), paging = QueryPaging(page, pageSize), sorting = QuerySorting("title", QuerySortDirection.DESCENDING))` runs the query. Map keys are parameter names. By default the query is unpaged and unsorted.
- Seeding: a query reads through its services. Register a reader or fake with fixed rows using `addService`. No Chronicle extender exists for queries.
- Configuration matches `CommandScenario`:
  - `addService`, `withServices`, `withPrincipal`, `withTenant`, `withTenantResolution`, `withCorrelationId`, `withAllowedValidationSeverity`, `withExposedExceptionDetails`, `addPolicy`.
  - `addFilter`, `addValidator` (`QueryValidator`), `addConceptValidator`, `addModelValidator`, `addConceptExclusion`, `addRenderer`, `addReadModelInterceptor`.
  - The JSON round trip is on by default. `withSerializationRoundTrip(false)` turns it off, or turn off one side with `withArgumentSerializationRoundTrip(false)` or `withResultSerializationRoundTrip(false)`.
- `QueryScenarioResult` assertions:
  - `shouldSucceed`, `shouldBeReady`, `shouldBeAuthorized`/`shouldBeUnauthorized`, `shouldBeValid`/`shouldBeInvalid`, `shouldHaveValidation(member, message, reason)`.
  - `shouldHaveData(expected)` checks the data. `shouldHaveData(Type::class.java)` returns it.
  - `shouldHavePaging(page, size, totalItems)` returns `PagingInfo`.
  - `shouldHaveChangeSet()` / `shouldHaveNoChangeSet()`.
  - `shouldHaveErrors`/`shouldHaveNoErrors`, `shouldHaveExceptionMessage`.
- Observable queries:
  - Create with `ObservableQueryScenario<T>(module, name)` or `(performer)`. Configure it the same way, plus `addEmissionGuard(guard)`. It has no serialization round trip, no exception-details switch and no reified `addService`.
  - `collect(maximumEmissions, timeoutMillis = 5_000, arguments, paging, sorting, transferMode = ObservableQueryTransferMode.FULL)` collects emissions. `DELTA` is the other transfer mode.
  - `maximumEmissions` is a cap, and one timeout covers both opening and collection. A timeout propagates as an exception.
- `ObservableQueryScenarioResult`:
  - `shouldSucceed()`: opening did not fail and every emission succeeded.
  - `shouldHaveEmissionCount(n)`: always add this when a count is promised.
  - `shouldHaveData(index, expected)`.
  - `shouldTerminateUnauthorized()`: the last emission was unauthorized because a guard denied it.
  - `shouldFail()` returns the opening `QueryResult`.
  - `emissions` and `failure` hold the raw values.

## Event scenario

Use `io.cratis.chronicle.testing` to test code that appends through an `IEventSequence`.

```kotlin
@Test
fun `checking in appends a check-in for the guest`(): Unit = runBlocking {
    val scenario = EventScenario()
    scenario.given("room-7", RoomBooked("Ada"))

    FrontDesk(scenario.eventLog).checkIn("room-7", "Ada")

    scenario.shouldHaveAppended<GuestCheckedIn>("room-7") { it.guest == "Ada" }
    scenario.shouldHaveAppendedExactly(1)
}
```

- `EventScenario(eventStoreName = "testing", namespace = "default")` exposes:
  - `eventLog: InMemoryEventSequence`, and the same log as `eventSequence: IEventSequence`.
  - `reset()` and `eventSourceIds()`.
- `given(eventSourceId, vararg events)` and `given(eventSourceId, event, options: AppendOptions)` seed preconditions. Seeded events are excluded from every assertion.
- `when`: call the code under test with `scenario.eventLog`, or call `scenario.eventLog.append(...)` or `appendMany(...)` yourself. Read `isSuccess` and `sequenceNumber` on the returned `AppendResult`.
- Assertions cover only events appended after the last `given`:
  - `shouldHaveAppended<T>(eventSourceId?, matching?)` returns the first match.
  - `shouldHaveAppendedExactly(count)` and `shouldHaveAppendedExactly<T>(count)`.
  - `shouldHaveAppendedNothing()` and `shouldNotHaveAppended<T>()`.
  - `eventsOf<T>()` and `eventsOf<T>(eventSourceId)` return the typed events.
- Log reads:
  - `eventLog.getTailSequenceNumber().value` gives the tail. Positions start at 0.
  - `eventLog.events` returns `AppendedEvent`s. Read `content` with `chronicleGson.fromJson(...)` to check the event at a position.
  - `eventLog.count`, `eventLog.isRedacted(sequenceNumber)` and `eventLog.clear()`.
- Fidelity: every append is serialized with the client serializer, so a non-serializable event fails here as it would against a kernel.

## Read-model scenario

```kotlin
val scenario = ReadModelScenario<RoomOccupancy>(RoomOccupancyReducer())
val state = scenario.fold("room-7", RoomBooked("Ada"), GuestCheckedIn("Ada"))
assertEquals(listOf("Ada"), state!!.guests)
```

- Constructor: `ReadModelScenario<T>(reducer, eventStoreName = "testing", namespace = "default")`. Give the type argument explicitly.
- Reducers only. Handlers are found by `@EventType` parameter and take one of these shapes: `(event)`, `(event, state)` or `(event, state, context)`. A handler may suspend.
- `fold(eventSourceId, vararg events)` returns the state, or `null`. Calling it again continues from the previous state for that source. Sources never share state.
- `stateFor(eventSourceId)`, `eventSourceIds()`, `eventLog` and `reset()`.
- Batch reducers (an `EventBatch` parameter) are called once per `fold`. A failed partition rethrows its error. A deferred partition throws `ReducerDeferred` (`eventSourceId`, `retryAfter`). Neither writes state.
- There is no initial-state seed. To start from a non-default state, call the handler directly with that state.

## Reactor scenario

None exists. A reactor method is a function of its event, so call it directly. For example, `CheckoutReactor().guestCheckedOut(GuestCheckedOut("Ada"))` returns the event that Chronicle would append. Assert on that return value.

## Running kernel and HTTP host

No kernel fixture or completion helper ships. Prove these with an application-provided integration test against a running kernel:

- persistence
- projections
- constraint and concurrency enforcement
- observer delivery

To prove delivery, wait with a deadline for an application or host notification tied to the observer and append under test, then assert the effect. Without that notification the harness cannot prove completion; observer snapshots are diagnostics, not a wait API. Do not poll or sleep. For HTTP routing and binding, use Spring Boot's own test support; Arc scenarios are not transport tests.

## Not supported in this SDK

- Fixing the clock or pinning generated values. Make time and ids command inputs, or services that you replace with `addService`.
- Slice; operations and compensation assertions; decision and validator helpers; `CommandAuthorization`; `CommandWiring`. Use the command scenario with `validate`, `withPrincipal` and `shouldBeUnauthorized`, or call the handler directly in the project’s test runner.
- Assertions on the exact rejection message, the tail sequence number or completed streams in a command scenario. Use `shouldHaveValidation(message = ...)` or `appendedEvents[i].sequenceNumber`.
- Given events that build command read models, and seeding events for a query. Use `withReadModel`/`withReadModelForKey`, or register a query service.
- Stream routes, decision reads and competing appends. `InMemoryEventSequence` throws `UnsupportedOperationException` for `AppendOptions.eventSource` or `eventStream` routing.
- Real constraint or concurrency enforcement in either in-memory log. Test how refusals are reported with `constraintViolation`/`concurrencyViolation`, and test enforcement on a kernel.
- Projection read-model scenarios (fluent or model-bound), strict subscription and fidelity, `ReactorScenario`, occurrence scenario and graph scenario. Use a running kernel, or call the function directly.

## Gotchas

- `shouldFail()` alone also passes when the command was unauthorized or a read model was missing. Pin the stage with `shouldBeAuthorized().shouldBeInvalid()`, or assert the exact validation, constraint or concurrency refusal.
- `shouldHaveAppendedEvent` fails when two events of the type were appended for that source. Use `appendedEvents` in that case.
- A setup mistake throws `ScenarioSetupException` before any pipeline runs: a command or query the module does not contain, a stale generated module, or `extension<T>()` (and so `chronicle()`) without its extender on the test classpath. Fix the setup; it is never a result to assert.
- The scenario's event store implements only the event log. A handler that reaches other `IEventStore` members gets `UnsupportedOperationException`.
