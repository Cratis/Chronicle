<!-- cratis-ai-managed: skills/cratis-arc-declare-command/references/kotlin.md -->
# Kotlin: declare a model-bound Arc command

## Contents

- The default: a command class with `handle`
- Body properties
- Dependencies
- Prepare values with `provide`
- What `handle` may return
- Command key and current state
- Command context
- Consume a returned value on the server
- Return Chronicle events
- Failures to recognise
- Policies, filters and execution scopes
- Manual module
- Not supported in this SDK

In the Spring Boot MVC application, apply `io.cratis.arc` (Kotlin/JVM and KSP), resolve dependencies from Maven Central, and add `io.cratis:arc-spring-boot-starter` plus `org.springframework.boot:spring-boot-starter-webmvc`. Spring discovers the generated artifact module. KSP generates the handler adapter; do not write a controller or a handler class. A class with a `handle` function and public properties but no `@Command` is never discovered; the build only warns (`ARCKSP0100`). The ticket names are illustrative: the application's own domain language replaces them.

## The default: a command class with `handle`

```kotlin
import io.cratis.arc.artifacts.Command

@Command
data class OpenTicket(val subject: TicketSubject) {
    suspend fun handle(tickets: TicketRepository): TicketOpened {
        val ticket = tickets.open(subject)
        return TicketOpened(ticket.id)
    }
}
```

`handle` is a public instance function; it may be a regular or a `suspend` function. The command accepts `POST` with a JSON body on a conventional route built from the configured prefix, the package segments and the kebab-cased class name; `POST <route>/validate` is its validate-only sibling. The pipeline returns a command result envelope. Host-wide `cratis.arc.endpoints.route-prefix` defaults to `api`, `segments-to-skip-for-route` to zero, and `include-command-name-in-route` to true. Keep generated proxy endpoint settings aligned with the host. For example, set `cratis.arc.endpoints.segments-to-skip-for-route=2` to omit two leading package segments; a namespace conflict still forces the command name.

## Body properties

- Public primary-constructor properties, then the remaining public declared properties, form the request body.
- Express wire intent with Kotlin types and constructor defaults (`val subject: String`, `val note: String? = null`, `val priority: Int = 1`). Document the command and fields with class KDoc and `@property` entries or property KDoc for generated clients.
- Keep server-only state non-public, or mark it `@field:JsonIgnore` or `@get:JsonIgnore`.
- Enums travel as integers (the ordinal, unless the enum implements `ArcEnum`), an interface-typed property needs `@DerivedType` on every implementation, and a `Map` needs `String` keys. The wire-types reference of the proxy generation skill has the full rules.
- A computed or read-only property reachable from command input is a compile error (`ARCKSP0300`): use a backed property, ignore it, or return a separate output type. Body `@JsonProperty` renames and write-only access are refused the same way.

## Dependencies

For `handle` or `provide`, request a collaborator by type (`@FromServices tickets: TicketRepository` makes the intent explicit). Resolution checks invocation infrastructure (`Job`, `CoroutineContext`), prepared values, owned read models, then services. No request-scoped thread-local state is used; take what the handler needs as a parameter.

## Prepare values with `provide`

Add `provide` when `handle` needs fetched or computed data. It runs after authorization and validation and before `handle`; the validate route never invokes it.

```kotlin
@Command
data class CloseTicket(@CommandKey val ticketId: TicketId) {
    suspend fun provide(tickets: TicketRepository): Any =
        tickets.find(ticketId)
            ?: ValidationResult.error("The ticket does not exist.", listOf("ticketId"))

    fun handle(ticket: Ticket, audit: AuditLog): TicketClosed {
        audit.record(ticket.id)
        return TicketClosed(ticket.id)
    }
}
```

| `provide` returns | Effect |
| --- | --- |
| One value | Passed to the `handle` parameter of that type. |
| `Pair`, `Triple`, `commandProvidedValuesOf(a, b, ...)` | Each value is matched to a `handle` parameter in declaration order and consumed once. |
| `ArcOneOf.of(value)` | The selected alternative is used. |
| `ValidationResult`, a non-empty collection of them, `AuthorizationResult`, `CommandResult` | A control signal: a blocking one stops the command before `handle`. |

## What `handle` may return

| `handle` returns | Effect |
| --- | --- |
| `Unit` | Success without a response. |
| A value | The response. |
| `ValidationResult.error(...)`, `.warning(...)`, `.information(...)` | Added to the result; a blocking severity refuses the command. |
| `Pair`, `Triple` | Each member is classified on its own. Exactly one member may be the client response; the others must be consumed on the server. |
| `ArcOneOf.of(value)` | The selected alternative is processed by the same rules. |
| A nested `CommandResult` | Its state is merged and a present successful response is processed. |
| `commandResponseValuesOf(a, b, ...)` | Processed at runtime, but untyped: it supplies no response type to the generated clients. Prefer the typed shapes. |

Two possible client values in one return type is a compile error (`ARCKSP0109`). `ArcOneOf` carries runtime alternatives only; it does not generate a union type.

## Command key and current state

Mark the identifying property with `@CommandKey` (`io.cratis.arc.artifacts`); exactly one is allowed (`ARCKSP0106`). A command that creates something needs no key. For a derived key implement `CommandKeyProvider`:

```kotlin
@Command
class ArchiveRegion(val region: String, val year: Int) : CommandKeyProvider {
    override fun commandKey(): Any = "$region/$year"

    suspend fun handle(archive: ArchiveService) = archive.run(region, year)
}
```

The key is captured before validation and is not checked for existence. A read model owned by a registered integration (Chronicle read models listed in the Chronicle options, or a Spring Data integration) may be an unannotated `handle` parameter; Arc loads it by the command key and tenant:

```kotlin
@Command
data class EscalateTicket(@CommandKey val id: TicketId) {
    suspend fun handle(ticket: TicketView, escalations: Escalations) = escalations.raise(ticket.id)
}
```

An absent required `ticket: TicketView` prevents invocation. Use `ticket: TicketView?` only if the decision handles absence; a nullable owned read still requires a key. For another lookup key, load explicitly in `provide`.

## Command context

`CommandContext` (`io.cratis.arc.commands`) is passed to filters, validators, response value handlers and execution scopes: `correlationId`, `command`, `commandType`, `commandKey`, `principal`, `tenantId`, `tenantNamespace`, `allowedValidationSeverity`, `values`, `providedValues`, `response`, `serviceResolver`.

Add values for every command with a `CommandContextValuesProvider` bean (`provide(command): Map<String, Any>`). Providers run in registration order for both execute and validate, before filters; a provider that throws fails the command and nothing later runs. Keep them free of writes. For example, `CommandContextValuesProvider { mapOf("channel" to "dispatch") }` contributes `context.values["channel"]`; later providers replace duplicate names. Read `eventMetadata` for resolved event defaults.

## Consume a returned value on the server

```kotlin
@Component
@HandlesCommandResponseValues(AuditEntry::class)
class AuditEntryResponseHandler(private val audit: AuditLog) : CommandResponseValueHandler {
    override fun canHandle(context: CommandContext, value: Any): Boolean = value is AuditEntry

    override suspend fun handle(context: CommandContext, value: Any): CommandResult<*> {
        audit.record(value as AuditEntry)
        return CommandResult.success(context.correlationId)
    }
}
```

`@HandlesCommandResponseValues` is compile-time metadata that removes the type from the client response; the Spring bean is the runtime registration and `canHandle` the runtime decision. Both are required. A value declared as handled that no registered handler accepts fails the command rather than leaking to the client.

## Return Chronicle events

With the `io.cratis:cratis` dependency, return the event from `handle`; do not append it yourself.

```kotlin
@Command
data class OpenTicket(@CommandKey val id: TicketId, val subject: TicketSubject) {
    fun handle(): TicketOpened = TicketOpened(subject)
}
```

- A plain event, or a non-empty collection or array of `@EventType` values, is appended to the event source named by the command key. Without a usable `@CommandKey` the command is refused; Arc never guesses an event source.
- `EventForEventSourceId` (`io.cratis.chronicle.eventSequences`) routes an event to another event source. A collection may mix plain and routed events; it is appended atomically.
- `EventsWithConcurrencyScopes` carries routed events with explicit per-source concurrency scopes. By default Arc checks each event source's current tail when it appends returned events; the first append is unchecked and scheduled events are not checked. A conflict fails the command with `concurrencyViolation`. To change this, register a `ConcurrencyScopeStrategy` bean (`io.cratis.arc.chronicle`). Return `null` to let Chronicle choose the scope, or `ConcurrencyScope.none` to skip the check for that source. `EventsWithConcurrencyScopes` bypasses the strategy.
- Class annotations set defaults for every returned event: `@CommandEventSourceType`, `@CommandEventStreamType`, `@CommandEventStreamId`, `@CommandEventSubject`. Implement `CommandEventStreamIdProvider` or `CommandEventSubjectProvider` when the value depends on the command instance; do not combine a provider with the matching annotation (`ARCKSP0110`). Metadata already on an `EventForEventSourceId` wins.
- All events of one outermost command commit together; a failed or cancelled nested command discards them all.

For example, return `Pair(TicketOpened(subject), TicketReceipt(id))` for an event plus a receipt. Declare `TicketOpened` with `@EventType`. To route explicitly, return `EventForEventSourceId(id.value(), TicketOpened(subject), eventStreamId = lane, tags = listOf("dispatch"), subject = customerId)`. Use `occurred` for a known original instant. With no overrides, source and stream types use Chronicle's default, and stream ID and subject fall back to the source ID. For static metadata use e.g. `@CommandEventSourceType("ticket")`; for a dynamic subject implement `override fun eventSubject(): String = customerId`, or `override fun eventStreamId(): String = lane` for a dynamic stream ID.

```kotlin
fun handle(): EventsWithConcurrencyScopes = eventsWithConcurrencyScopes {
    event(ticketId, TicketClosed(ticketId))
    event(queueId, TicketRemoved(ticketId))
    concurrencyScope(ticketId) { withEventSourceId() }
}
```

Give each event an explicit source in this builder; `event` and `concurrencyScope` take the source ID as a `String`, so pass `ticketId.value()` for a concept. The Chronicle batch is atomic, not a distributed transaction with external services or databases.

## Failures to recognise

These are thrown during registration or execution. During execution the pipeline turns them into a failed result (`hasExceptions`, HTTP 500, details redacted for callers); fix the cause instead of catching them.

| Exception | Cause | Fix |
| --- | --- | --- |
| `CannotResolveCommandDependency` | A `handle` or `provide` parameter could not be resolved or resolved to null. Carries `commandType`, `methodName`, `parameterName`, `dependencyType`. | Register the bean, or correct the parameter type. |
| `MissingServiceException` | `services.require<T>()` found no service. | Register it, or use `services.resolve<T>()` and handle null. |
| `UnableToResolveReadModelFromCommandContext` | A read-model parameter was requested but the command has no key. | Add `@CommandKey` or implement `CommandKeyProvider`. |
| `MultipleReadModelResolversForCommandException` | Two integrations claim the same read model with equal ownership. | Keep the read model in one store integration. |
| `MultipleUnhandledCommandResponseValuesException` | A returned `Pair`, `Triple` or `commandResponseValuesOf(...)` left more than one value that no server-side consumer took. | Return one client response, or add a consumer for the others. |
| `DuplicateCommandHandlerException` | Two handlers were registered for one command type (startup). | Remove the duplicate manual registration or duplicate module. |

## Policies, filters and execution scopes

- Require authentication with `@Authorize`; narrow it with `@Authorize(policy = "dispatch", roles = ["operator"], schemes = ["internal"])`. `@Roles("operator", "supervisor")` requires membership in at least one listed role. Use `@AllowAnonymous` only for intentionally public commands.
- Use `@TreatWarningsAsErrors` to block on warnings. `@AllowCallerValidationSeverity(maximum = ValidationResultSeverity.Warning)` caps the HTTP caller's `X-Allowed-Severity` for this command instead of the host cap (normally Warning); the host can ignore that header altogether. Never make invariants caller-relaxable.
- For refusal from a domain exception, implement `ValidationFailure` on it: `override val validationResults = listOf(ValidationResult.error("Ticket is closed.", listOf("id")))`. Put preflight rules in validators, not the handler.
- Register a `CommandFilter` bean for shared preflight and execution checks. For access decisions implement `AuthorizationCommandFilter` so the check runs before ordinary filters:

```kotlin
@Component
class DispatchAccess : AuthorizationCommandFilter {
    override suspend fun execute(context: CommandContext): CommandResult<*> =
        if (context.command is CloseTicket && !context.principal.isInRole("operator"))
            CommandResult.unauthorized(context.correlationId, "Operator required.")
        else CommandResult.success(context.correlationId)
}
```

- For execution-only infrastructure register a `CommandExecutionScope` bean. Implement `override fun begin(context: CommandContext)` to open the unit of work and `override suspend fun complete(context: CommandContext, result: CommandResult<*>): CommandResult<*>?` to commit on `result.isSuccess`, otherwise roll back. Completion runs in reverse begin order; return `null` to leave the result unchanged.
- Gate what is offered with `@AvailableFor("Plus")`, `@AvailableNot("Trial")` or `@AvailableWith("Paid")` on the command class. The gate runs before authorization once an `AvailabilityOptions` bean exists; see `cratis-screenplay-availability` (where installed).

## Manual module

Only when supplying an artifact manually, implement `CommandHandler` with its exact `commandType`, a `CommandDescriptor`, and `suspend fun invoke(context: CommandContext): Any?`. For example, an input-free command can use `CommandDescriptor("RefreshQueue", RefreshQueue::class.java.name)`; register the handler in an `ArcArtifactModule` bean (`object : ArcArtifactModule(listOf(handler), emptyList()) {}`). Keep metadata consistent with invocation; prefer KSP for application commands. A descriptor by itself does not install a handler.

## Not supported in this SDK

- No explicit-offset annotation: accept offset-bearing input (`OffsetDateTime`) or validate raw text if preserving the submitted offset matters.
- No property-level alternate-key lookup or declarative protected decision: load explicitly and use Chronicle concurrency scopes when freshness matters. No generated-value parameters: allocate through a service in `handle`.
- No stream-completion command outcome or built-in operation return: use an explicit store/service workflow; do not replay an append to retry a later effect.
- No command audit-exclusion attribute: keep secrets out of the command and resolve them server-side. `JsonIgnore` is not an audit policy.
- No per-command route, grouping, discovery-hiding or protocol-only annotation: use host-wide route conventions and authorization. For an internal-only operation keep it out of the HTTP command module.
- No controller-action wrapper/opt-out: use the generated command endpoint, or an ordinary Spring MVC endpoint for native HTTP semantics.
