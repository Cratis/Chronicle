<!-- cratis-ai-managed: skills/cratis-platform-deliver-slice/references/kotlin.md -->
# Deliver a slice in a Kotlin application

## Contents

- Setup
- Layout
- Deciding
- Serving
- Reactions
- Specifications
- Gates
- Inspecting
- Not supported in this SDK

Names are illustrative (a parking office issuing permits); use the application's own domain language.

## Setup

- Start from the Kotlin `cratis` template (`cratis new --language kotlin -n <Name>`) or follow
  `cratis-platform-start-application`. It is a Spring Boot application built with Gradle: plugins
  `com.google.devtools.ksp` and `io.cratis.arc`, the dependency `io.cratis:cratis` (Arc, its Chronicle
  integration and the Spring Boot starters) and `spring-boot-starter-webmvc`.
- The `cratisArc { }` block sets `moduleName` (names the generated module), `endpoints { routePrefix;
  segmentsToSkip }` (HTTP routes) and `proxies { outputDirectory; segmentsToSkip; removeStaleGeneratedFiles }`
  (the TypeScript client). The template writes proxies to `build/generated/arc-proxies`, which Vite
  aliases as `Api`.
- Chronicle settings live under `cratis.chronicle.*` (`connection-string`, `event-store`, `namespace`).
  Use a disposable `namespace` for trial runs.
- **Artifact registration.** Without an own `ChronicleOptions` bean the starter scans the application's
  packages (or `cratis.chronicle.artifact-packages`) for event types, read models, projections, reducers
  and reactors. The template replaces that with a `ChronicleConfiguration` bean that lists every artifact
  in `KnownClientArtifacts(...)`: in such a project, add each new event type, read model, reducer and
  reactor to that list, or it is never registered.
- Add `io.cratis:arc-testing` to the test configuration and set up JUnit 5. Add
  `io.cratis:chronicle-testing` for reducer scenarios. The template has no tests.

## Layout

The backend slice is a lower-case package under the application's base package; the screen keeps the
`<Module>/<Feature>/<Slice>/` folder at the repository root.

```text
src/main/kotlin/<base>/permits/issuing/PermitId.kt          shared concept, feature level
src/main/kotlin/<base>/permits/issuing/issue/Issue.kt       command, validator, event type
src/main/kotlin/<base>/permits/issuing/active/Active.kt     read model, projection, query
src/test/kotlin/<base>/permits/issuing/issue/IssueTests.kt  specifications
Permits/Issuing/Issue/IssueDialog.tsx                       the slice's screen
Permits/Issuing/Issuing.tsx                                 composition page, routed in App.tsx
build/generated/arc-proxies/                                generated client, never edited
```

Proxy paths are the Kotlin package minus `proxies.segmentsToSkip` leading segments. The template skips
five (`com.example` plus module, feature and slice), so screens import `Api/IssuePermit`; lower the
setting to keep module and feature folders.

A concept that travels in commands, events and read models implements Fundamentals `ConceptAs`
(`fun value()`), which Arc binding, proxies and Chronicle all read as the bare value; Chronicle's
`ConceptAs` is a deprecated alias of it.

```kotlin
import io.cratis.fundamentals.concepts.ConceptAs

data class PermitId(private val id: String) : ConceptAs<String> {
    override fun value(): String = id
}
```

## Deciding

```kotlin
import io.cratis.arc.artifacts.Command
import io.cratis.arc.artifacts.CommandKey
import io.cratis.arc.authorization.Roles
import io.cratis.arc.validation.FluentModelValidator
import io.cratis.chronicle.events.EventType

@EventType(id = "permit-issued")
data class PermitIssued(val plate: String)

@Command
@Roles("Clerk")
data class IssuePermit(@CommandKey val permitId: PermitId, val plate: String) {
    fun handle(): PermitIssued = PermitIssued(plate.trim())
}

class IssuePermitRules : FluentModelValidator<IssuePermit>(IssuePermit::class.java) {
    init {
        ruleFor("plate").notEmpty().withMessage("Enter the registration plate.")
    }
}
```

- **Command** — `@Command` data class with one `handle` function; KSP generates the handler, the route
  and the proxy metadata, and reports shape errors as build failures (`cratis-arc-declare-command`).
- **Event source key** — exactly one `@CommandKey` property (`String`, `UUID`, number or a concept).
  Returned plain events are appended to it; without a usable key the command is refused with a
  `commandKey` validation result.
- **Returned events** — return one `@EventType` value, or a non-empty list or array of them, appended
  atomically. Return `EventForEventSourceId(otherId, event)` (`io.cratis.chronicle.eventSequences`) for an
  event that belongs to another source; a list may mix both forms. Return `Unit` (or `null` for a
  nullable return) when nothing happens. Never inject `IEventStore` to append inside `handle`.
- **Response value** — `fun handle(): Pair<PermitId, PermitIssued>`: one member is the client response,
  the other is appended. A new identity is not the command key: route its event with
  `EventForEventSourceId`.
- **Event type** — `@EventType(id = ..., generation = ..., tombstone = ...)`; without `id` the identifier
  is the class simple name, so renaming the class changes it. Set `id` before the first event is stored.
- **Input validation** — a top-level, no-argument `FluentModelValidator` with literal member names
  (shared with the client), Jakarta Bean Validation on fields, or a `CommandValidator` bean for
  server-only rules (`cratis-arc-validation-kotlin` where installed). Fluent length rules such as `notEmpty()` need a
  `String`, collection or array member; validate a concept with a concept validator.
- **Values for `handle`** — a read model registered with Chronicle may be a plain `handle` parameter; Arc
  loads it by the command key (a non-null parameter refuses the command when the instance is missing).
  Other collaborators come from Spring (`@FromServices` makes it explicit); add `fun provide(...)` to
  compute values before `handle`.
- **Rule over stored state** — return `eventsWithConcurrencyScopes { event(id, e); concurrencyScope(id)
  { ... } }` (`io.cratis.arc.chronicle`) so the append fails if the history the decision read has moved;
  every event in it names its source (`cratis-chronicle-protect-decision`).
- **Uniqueness** — `@Unique(id = ..., message = ...)` on the event property or class, released with
  `@RemoveConstraint` (`io.cratis.chronicle.constraints`). A violation returns a failed result naming
  the constraint (`cratis-chronicle-constrain-append`).
- **Authorization** — `@Roles("Clerk")`, `@Authorize(policy = ..., roles = [...], schemes = [...])` or
  `@AllowAnonymous` (`io.cratis.arc.authorization`) on the class or the operation. An undeclared command
  or query still requires an authenticated caller; the template's samples are `@AllowAnonymous`.
- **Secret field** — the causation of an appended event records only the command type and its key,
  never other field values, so there is no not-audited marker and none is needed. Never make a secret
  the command key.

## Serving

```kotlin
import io.cratis.arc.artifacts.FromServices
import io.cratis.arc.artifacts.ReadModel as ArcReadModel
import io.cratis.chronicle.IEventStore
import io.cratis.chronicle.projections.FromEvent
import io.cratis.chronicle.projections.FromEventSourceId
import io.cratis.chronicle.readModels.ReadModel as ChronicleReadModel
import kotlinx.coroutines.flow.Flow

@ArcReadModel
@ChronicleReadModel
@FromEvent(PermitIssued::class)
data class ActivePermit(
    @FromEventSourceId val id: String = "",
    val plate: String = ""
) {
    companion object {
        @JvmStatic
        fun allActivePermits(@FromServices eventStore: IEventStore): Flow<List<ActivePermit>> =
            eventStore.readModels.materialized.observeInstances(ActivePermit::class)
    }
}
```

- **Read model with a projection** — Arc `@ReadModel` makes it queryable; Chronicle `@ReadModel` plus
  model-bound annotations (`@FromEvent`, `@FromEventSourceId`, `@SetFrom`, `@RemovedWith`, `@Join`, ...)
  define the projection. Matching property names map automatically. Give every property a default
  (`cratis-chronicle-project-view`).
- **Reducer** — `@Reducer` class with handlers `(event)`, `(event, state)` or `(event, state, context)`
  returning the new state (`cratis-chronicle-reduce-state` where installed).
- **Queries** — public `@JvmStatic` functions on the read model's companion object. Route: prefix,
  package segments and function name, unless `@Path` pins it (`cratis-arc-expose-query`).
- **Snapshot query** — return `T?`, `List<T>` or a page: `materialized.getInstances(Type::class, skip,
  take)` for a list, `readModels.getInstanceByKey(Type::class, key)` for one instance.
- **Observable query** — return `Flow<List<T>>` or `Flow<T>`; `materialized.observeInstances` emits the
  window again whenever it changes.
- **Paging and sorting** — both materialized calls return a window (`skip = 0`, `take = 50` by default);
  for unbounded collections take paging from `QueryContext` (`cratis-arc-page-query` where installed).

`readModels.getInstances(Type::class)` (without `materialized`), used by the template's listing, rebuilds
every instance by replaying events in process; do not serve a screen from it.

## Reactions

A Kotlin reactor appends what it returns, but only `@EventType` values (or `EventForEventSourceId`); a
returned command is silently ignored. Hand a follow-up command to Arc explicitly:

```kotlin
import io.cratis.arc.chronicle.ChronicleCommandSideEffectHandler
import io.cratis.arc.chronicle.ExecuteCommandsAsSystem
import io.cratis.chronicle.events.EventContext
import io.cratis.chronicle.observation.OnceOnly
import io.cratis.chronicle.observation.Reactor

@Reactor
@ExecuteCommandsAsSystem("Notifier")
class PermitLetters(private val commands: ChronicleCommandSideEffectHandler) {
    @OnceOnly
    suspend fun permitIssued(event: PermitIssued, context: EventContext) {
        val result = commands.execute(SendPermitLetter(PermitId(context.eventSourceId)), javaClass, context)
        check(result.isSuccess) { "Permit letter for ${context.eventSourceId} was refused." }
    }
}
```

- **Reactor** — `@Reactor(id = ..., eventSequence = ...)` class; each method whose first parameter is an
  event type handles that type, optionally with `EventContext`, and may suspend. Spring constructs it
  with constructor injection; `@Component` is optional (`cratis-chronicle-react-to-fact`).
- **Follow-up command** — inject `ChronicleCommandSideEffectHandler` and call `execute(command,
  javaClass, context)` (one command or a non-empty collection, run in order, stopping at the first
  failure). It runs the full pipeline with the event's correlation, causation and namespace. Throw on a
  failed result so the partition is reported failed instead of the event counting as handled.
- **System roles** — without the annotation the command uses the event's causing identity and no roles.
  A known identity with a subject authenticates; an unset or unknown identity does not.
  `@ExecuteCommandsAsSystem("Role", ...)` uses the authenticated system identity with those roles.
- **Once-only** — `@OnceOnly` on the class excludes the whole reactor from replay; on a method it skips
  only that handler during replay. The follow-up must still be idempotent.
- **Received facts** — select the inbox sequence with `@Reactor(eventSequence = ...)` or
  `@EventSequence(...)` (`io.cratis.chronicle.observation`) (`cratis-chronicle-publish-contract` where installed).
- **Outside input** — inject `CommandPipeline` and call `execute(command, CommandExecutionOptions(
  correlationId, principal, serviceResolver, tenantId = ..., tenantNamespace = ...))`
  (`cratis-arc-invoke-command` where installed).

## Specifications

```kotlin
import io.cratis.arc.chronicle.chronicle
import io.cratis.arc.testing.CommandScenario
import io.cratis.arc.authorization.ArcPrincipal
import io.cratis.arc.generated.ParkingOfficeArcArtifactModule
import kotlinx.coroutines.runBlocking
import org.junit.jupiter.api.Test

class IssuePermitTests {
    private val clerk = ArcPrincipal(name = "clerk", isAuthenticated = true, roles = setOf("Clerk"))
    private fun scenario() = CommandScenario(ParkingOfficeArcArtifactModule(), IssuePermit::class.java)
        .withPrincipal(clerk)

    @Test
    fun `issues the permit once`(): Unit = runBlocking {
        val scenario = scenario()
        scenario.execute(IssuePermit(PermitId("p-1"), "AB 12345")).shouldSucceed()
        scenario.chronicle().shouldHaveAppendedEvents(1)
            .shouldHaveAppendedEvent<PermitIssued>("p-1")
    }

    @Test
    fun `refuses a blank plate and appends nothing`(): Unit = runBlocking {
        val scenario = scenario()
        scenario.execute(IssuePermit(PermitId("p-1"), " ")).shouldBeAuthorized().shouldBeInvalid()
            .shouldHaveValidation(member = "plate")
        scenario.chronicle().shouldHaveNoAppendedEvents()
    }
}
```

- **Command scenario** — `CommandScenario(<ModuleName>ArcArtifactModule(), Cmd::class.java)` runs the real
  pipeline in process with an in-memory Chronicle log, no Spring and no kernel. The module lives in
  `io.cratis.arc.generated` and is named by `cratisArc.moduleName`. `execute` and `validate` suspend:
  declare `: Unit = runBlocking { ... }`, or JUnit silently skips the test.
- **Result assertions** — `shouldSucceed`, `shouldBeAuthorized`, `shouldBeUnauthorized`, `shouldBeInvalid`,
  `shouldHaveValidation(member, message, reason)`, `shouldHaveResponse(Type::class.java)`,
  `shouldHaveConstraintViolation(id)`, `shouldHaveConcurrencyViolation(id)`.
- **Appended events** — `chronicle().appendedEvents`, `shouldHaveAppendedEvents(n)`,
  `shouldHaveNoAppendedEvents()`, `shouldHaveAppendedEvent<T>(eventSourceId)`.
- **Given events and pinned read models** — `givenChronicle().events(id, ...)` seeds history,
  `constraintViolation(...)` and `concurrencyViolation(...)` make the next append fail. Given events do
  not build `handle` read models: pin them with `withReadModelForKey(Type::class.java, key, model)`.
  Register collaborators with `addService`, a fixed clock included.
- **Reducer scenario** — `ReadModelScenario<T>(reducer).fold(id, events...)` (`io.cratis.chronicle.testing`).
- **Projection** — no in-process scenario: prove it against a running kernel (append, wait for the
  observer, read the instance).
- **Reactor** — no scenario. Keep the event-to-command mapping in a plain function and specify it
  directly; prove the command with a command scenario and the subscription at runtime.

## Gates

| Phase | Command | Passes when |
| --- | --- | --- |
| Backend | `./gradlew build` | No compile or KSP errors, no new warnings |
| Specifications | `./gradlew test --tests '<base>.permits.issuing.*'` | Tests ran and passed; check `build/test-results` for a non-zero count |
| Client, if generated | `./gradlew generateArcProxies` (also attached to `build` by the Arc plugin) | The command and query files exist in the proxy output with the backend's names |
| Frontend, if present | `yarn lint`, then `yarn build` | No errors |

The proxy task reads the generated Arc artifact manifests. If the frontend imports proxies, build the
backend first. Substitute the project's package manager for Yarn. To see it work: `docker compose up -d`
(local kernel), `./gradlew bootRun` (port 8080) and, if using the Vite frontend, `yarn dev`.

## Inspecting

- `GET /.cratis/commands` and `/.cratis/queries` on the running host list what is exposed (anonymous).
- The host refuses to start when the endpoint settings it runs with differ from those the proxies were
  generated with; fix the `cratisArc` block rather than the proxies.
- Event and observer checks use the `cratis` CLI as described in the skill.

## Not supported in this SDK

- Returning a command from a reactor: it is ignored. Use `ChronicleCommandSideEffectHandler`.
- Command operations: run the outside call from a reactor after the commit and record its outcome as an
  event.
- Proxy check mode: rebuild and compare the proxy output with version control; rely on the startup
  endpoint check.
- Publishing a command or query as an MCP tool: expose it over HTTP and call it from the agent's host.
- `cratis screenplay conform` on source: use `cratis screenplay conform-namespace` against a running
  store.
- Projection and reactor scenarios: see Specifications.
