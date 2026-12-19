<!-- cratis-ai-managed: skills/cratis-arc-testing-kotlin/references/kotlin.md -->
# Kotlin: Arc scenarios

## Contents

- Setup
- Default path
- Command scenario
- Query scenarios
- Assertions
- Chronicle appends
- Scenario extenders
- Gotchas

Names in the examples are illustrative.

## Setup

- Add `io.cratis:arc-testing` and JUnit Jupiter to Gradle's `testImplementation` configuration using the project's dependency management. Kotlin specs live in `src/test/kotlin`.
- When the application appends events, it already depends on `io.cratis:cratis` or `io.cratis:arc-chronicle-spring-boot-starter`. With `arc-testing` also on the test classpath, the Chronicle scenario extension is discovered automatically.
- Scenarios take the module KSP generates: `io.cratis.arc.generated.<ModuleName>ArcArtifactModule`, where `<ModuleName>` is the `cratisArc { moduleName }` value (the `arc.moduleName` KSP option). Construct it with `<ModuleName>ArcArtifactModule()`.
- Act methods suspend. Write each test as `fun ...(): Unit = runBlocking { ... }`.

## Default path

In `for_OpenTicket/when_opening_a_ticket.kt`, assume `OpenTicket` appends a `TicketOpened` event declared as a data class.

```kotlin
class when_opening_a_ticket {
    private val module = SupportArcArtifactModule()

    @Test
    fun `opens a ticket`(): Unit = runBlocking {
        val scenario = CommandScenario(module, OpenTicket::class.java)
            .withPrincipal(ArcPrincipal("agent-7", isAuthenticated = true, roles = setOf("agent")))

        scenario.execute(OpenTicket("ticket-1", "Printer offline"))
            .shouldBeAuthorized()
            .shouldBeValid()
            .shouldSucceed()

        val opened = scenario.chronicle().shouldHaveAppendedEvent<TicketOpened>("ticket-1")
        assertEquals(TicketOpened("Printer offline"), opened)
    }
}
```

Imports: `io.cratis.arc.testing.CommandScenario`, `io.cratis.arc.chronicle.chronicle`, `io.cratis.arc.authorization.ArcPrincipal`, `kotlinx.coroutines.runBlocking`. Create a new scenario per test; there is nothing to dispose.

## Command scenario

Construct with `CommandScenario(module, Command::class.java)`, or `CommandScenario(handler)` for a single handler. Every arrange call returns the scenario.

- `addService(Type::class.java, instance)` or `addService<Type>(instance)`; `withServices(ScenarioServiceResolver.builder().put(Type::class.java, instance).build())` replaces the set. To clear it, pass `ScenarioServiceResolver.empty()`.
- On a resolver, `toBuilder()` copies its registrations, `put(Type::class.java, instance)` returns a new resolver, and `resolve(Type::class.java)`, `contains(Type::class.java)` and `size` inspect the exact-type registrations.
- `withPrincipal(ArcPrincipal(name, isAuthenticated = true, roles = ..., id = ..., claims = listOf(IdentityClaim(type, value)), authenticationScheme = ...))`.
- `addPolicy("name") { principal -> AuthorizationResult.success() }` or `AuthorizationResult.failure("reason")`.
- `withTenant(tenantId)` or `withTenant(tenantId, tenantNamespace)`.
- `withTenantResolution(HeaderTenantIdResolver(), TenantResolutionContext(headers = mapOf("X-Cratis-Tenant-Id" to "tenant-one")))`; the context also takes `query`, `host`, `claims` and `principal`. This sets tenant context from the resolver output, without checking required tenancy or tenant access. Assert host rejection over HTTP.
- `withCorrelationId(uuid)`; `withAllowedValidationSeverity(ValidationResultSeverity.Warning)` or `null`.
- `addValidator(CommandValidator)`, `addConceptValidator(...)`, `addModelValidator(...)`, `addConceptExclusion(ConceptValidationExclusion(OwnerType::class.java, "member"))`.
- `addFilter(CommandFilter)`, `addScope(CommandExecutionScope)`, `addResponseHandler(CommandResponseValueHandler)`, `addContextValuesProvider { command -> mapOf("key" to value) }`.
- `withReadModel<View>(view)`, `withReadModelForKey<View>("ticket-1", view)` (class forms: `withReadModel(View::class.java, view)`); pass `null` to pin absence.
- `addReadModelResolver(CanResolveReadModelForCommand)` with `ReadModelForCommandOwnership.DECLARED` or `FALLBACK`.
- `withExposedExceptionDetails(false)` sets the pipeline context flag; it does not redact the scenario result. Assert exception redaction over HTTP.
- `withSerializationRoundTrip(false)` skips command input serialization. With the round trip on, a serialization failure throws from `execute` or `validate` rather than returning validation feedback.
- `addExtension(extender)`, `extension<MyExtender>()`.
- Act: `execute(command)` or `validate(command)`, both returning `CommandScenarioResult`.

## Query scenarios

- Use the generated module and `FullyQualifiedQueryName("<read-model qualified name>.<query function>")`, for example `QueryScenario<TicketView>(module, FullyQualifiedQueryName("com.example.support.TicketView.byId"))`. For a framework spec pass a manual `QueryPerformer` instead. Inspect `queryName` on either scenario when diagnosing selection.
- `perform(mapOf("id" to "ticket-1"))`; add `paging = QueryPaging(page, pageSize)` and `sorting = QuerySorting("subject", QuerySortDirection.DESCENDING)` when the promise is about paging or order.
- Both query scenarios support `addValidator(QueryValidator)`, `addFilter(QueryFilter)`, `addRenderer(QueryRendererFor)` and `addReadModelInterceptor(InterceptReadModel)`. Services, principal, policy, tenant, correlation, severity, model and concept validation work as for commands, except for the reified service helper (see Gotchas).
- For `QueryScenario`, `withSerializationRoundTrip(false)` disables **both** argument and result-data round trips. Use `withArgumentSerializationRoundTrip(false)` or `withResultSerializationRoundTrip(false)` to disable only one. Round-trip failures throw from `perform`, not as a failing query result. `withExposedExceptionDetails(false)` only sets the context flag, as for commands.
- `ObservableQueryScenario<List<TicketView>>(module, name).collect(maximumEmissions = 2)`; set `timeoutMillis`, `arguments`, `paging`, `sorting` or `transferMode = ObservableQueryTransferMode.DELTA` when the spec needs them. In delta mode check the initial list with `shouldHaveData(0, expected)` and later `emissions[index].changeSet` against the last delivered list.
- With `addEmissionGuard`, return an `ObservableQueryEmissionVerdict` in a completion stage. For example, `addEmissionGuard { CompletableFuture.completedFuture(ObservableQueryEmissionVerdict.SUPPRESS) }` withholds all emissions. `ALLOW` permits delivery, `DENY_AND_TERMINATE` ends the stream unauthorized, and guard errors fail closed.

## Assertions

- Command: `shouldSucceed`, `shouldFail`, `shouldBeAuthorized`, `shouldBeUnauthorized`, `shouldBeValid`, `shouldBeInvalid`, `shouldHaveValidation(member = ..., message = ..., reason = ValidationResultReasons.RULE)`, `shouldHaveErrors`, `shouldHaveNoErrors`, `shouldHaveExceptionMessage(text)`, `shouldHaveResponse(Type::class.java)`, `shouldHaveNoResponse`, `summary()`, `result`.
- For business rejection, do not stop at `shouldBeInvalid()`, which also passes for `VALIDATOR_FAILED`. For a subject rule, use `result.shouldBeAuthorized().shouldHaveValidation(member = "subject", reason = ValidationResultReasons.RULE)` and assert no append. For an intentionally missing dependency, match `DEPENDENCY_UNAVAILABLE` directly.
- Reasons: `RULE`, `VALIDATOR_FAILED`, `DEPENDENCY_UNAVAILABLE`, `MALFORMED_REQUEST`, `CONSTRAINT_VIOLATION`, `CONCURRENCY_VIOLATION`.
- Query: `shouldSucceed`, `shouldBeReady`, authorization, validation and error assertions, `shouldHaveData(expected)`, `shouldHaveData(Type::class.java)`, `shouldHavePaging(page, size, totalItems)`, `shouldHaveChangeSet`, `shouldHaveNoChangeSet`, `summary()`, `result`.
- Observable: `shouldSucceed`, `shouldFail()` (returns the failing result), `shouldHaveEmissionCount(n)`, `shouldHaveData(index, expected)`, `shouldTerminateUnauthorized`, `failure`, `emissions`.

## Chronicle appends

Import from `io.cratis.arc.chronicle`.

- `scenario.givenChronicle().events("ticket-1", TicketOpened("Printer offline"))`, or `.forEventSource("ticket-1").events(...).and()` for several sources.
- `givenChronicle().constraintViolation("unique-subject", "Subject taken")` (optional `details` map); `givenChronicle().concurrencyViolation("ticket-1", expectedSequenceNumber, actualSequenceNumber)`.
- `scenario.chronicle().shouldHaveAppendedEvent<TicketOpened>("ticket-1")`, `shouldHaveAppendedEvent<TicketOpened>()`, `shouldHaveAppendedEvents(count)`, `shouldHaveNoAppendedEvents()`, `appendedEvents` (`eventSourceId`, `event`, `sequenceNumber`).
- On the result: `shouldHaveConstraintViolation("unique-subject")`, `shouldHaveConcurrencyViolation()` or `shouldHaveConcurrencyViolation("ticket-1")`.
- Events must carry Chronicle's `@EventType`.

## Scenario extenders

Implement `CommandScenarioExtender.extend(context)`; the context offers `commandHandlers`, `addScope`, `addResponseHandler`, `addReadModelResolver`, `addService` and `addPolicy`. List the class in `META-INF/services/io.cratis.arc.testing.CommandScenarioExtender`. Specs retrieve it with `scenario.extension<MyExtender>()`.

## Gotchas

- Declare `: Unit` on `runBlocking` tests; otherwise the method returns the last expression's value and JUnit does not run it.
- `addService(instance)` uses the inferred type, not the type requested by the handler. Use `addService<Type>(instance)` or pass the exact requested class when registering a service under an interface.
- Not supported in `ObservableQueryScenario`: reified `addService` — use its class form; exception-detail and round-trip switches — use a one-shot scenario for round-trip checks or HTTP for wire behavior.
- `ScenarioSetupException` means the scenario itself is misconfigured, not that the code under test failed: the command or query is not in the module (not annotated, wrong module, wrong query name), a handler could not be registered, or an extension such as `chronicle()` is not configured.
- Commands and read models declared in test sources are only generated when the build adds `kspTest("io.cratis:arc-ksp")`.
- A pinned absence gives a Kotlin nullable parameter `null`; a non-null parameter fails validation as dependency-unavailable.
