<!-- cratis-ai-managed: skills/cratis-arc-validation-kotlin/references/kotlin.md -->
# Kotlin: validate command inputs and query arguments

## Contents

- Prerequisites
- Shared member rules
- Query arguments
- Constraint annotations
- Server-only validators
- Concepts and exclusions
- Findings, severity and preflight
- Diagnose a missing rule
- Not supported in this SDK

## Prerequisites

Start from an Arc Spring Boot application. Names in the examples are illustrative.

Apply the `io.cratis.arc` Gradle plugin, which supplies the Arc library, the compiler plugin and the dependency index that shared rules need. Give the module an identity and a proxy output directory; without the directory no client is generated. Run the build on a full JDK 17 or 21: the compiler step that extracts shared rules needs the JDK's compiler module.

```kotlin
cratisArc {
    moduleName.set("Shipping")
    proxies {
        outputDirectory.set(layout.buildDirectory.dir("generated/arc-proxies"))
    }
}
```

## Shared member rules

Put the validator next to its model. Kotlin's default public final class with a primary no-argument constructor satisfies the declaration contract; no bean or registration is needed.

```kotlin
import io.cratis.arc.validation.FluentModelValidator

data class Parcel(val weight: Double?, val label: String?)

@Command
data class Dispatch(val destination: String?, val contactEmail: String?, val parcels: List<Parcel>) {
    fun handle() { /* ship */ }
}

class DispatchRules : FluentModelValidator<Dispatch>(Dispatch::class.java) {
    init {
        ruleFor("destination").notEmpty().withMessage("Supply a destination.").maxLength(80)
        ruleFor("contactEmail").notNull().emailAddress()
        ruleFor("parcels").notEmpty()
    }
}

class ParcelRules : FluentModelValidator<Parcel>(Parcel::class.java) {
    init {
        ruleFor("weight").notNull().greaterThan(0).lessThanOrEqual(50)
        ruleFor("label").matches("^[A-Z]{3}-\\d{4}$")
    }
}
```

- Use exactly one `init` block containing only `ruleFor("member")` chains with literal arguments. No fields, helpers, extra constructors, local variables, branches, lambdas, string templates or computed arguments.
- A member is a public property with a default getter or `get() = field`. A transforming getter such as `field.trim()` is rejected.
- `ParcelRules` applies to every present element of `parcels` without `@Valid`; the finding is reported at `parcels[0].weight`.
- Numeric literals may be decimal integer, fractional or exponent forms with an optional leading minus; hexadecimal and underscore-separated literals are rejected.
- `DispatchRules().validate(dispatch)` evaluates only that declaration's own member rules, returning relative members such as `destination`. Use it in a unit check; it runs no pipeline and does not descend into `parcels`.

Observe: as an authenticated caller, `POST <command route>` with a blank destination returns `isSuccess: false` and a `validationResults` entry with message `Supply a destination.` and `members: ["destination"]`, and the handler does not run. An unauthenticated request is refused before validation unless the command is `@AllowAnonymous`. The regenerated client reports the same finding before sending.

## Query arguments

A model argument with shared rules needs the QUERY transport, which the build and the host enable by default; prefer it on the query with `@QueryHttpMethod(QueryHttpMethodType.QUERY)`. If a project has turned it off, turn it back on in both places together, `cratisArc { endpoints { enableQueryHttpMethod.set(true) } }` and `cratis.arc.endpoints.enable-query-http-method=true`, because startup rejects a mismatch.

```kotlin
import io.cratis.arc.queries.QueryHttpMethod
import io.cratis.arc.queries.QueryHttpMethodType

data class DispatchFilter(val destination: String?)

class DispatchFilterRules : FluentModelValidator<DispatchFilter>(DispatchFilter::class.java) {
    init {
        ruleFor("destination").notEmpty()
    }
}

@ReadModel
data class DispatchSummary(val destination: String) {
    companion object {
        @QueryHttpMethod(QueryHttpMethodType.QUERY)
        fun matching(filter: DispatchFilter? = null): List<DispatchSummary> = TODO()
    }
}
```

The request body is an envelope: `{"arguments":{"filter":{"destination":""}}}` is rejected before invocation at `filter.destination`. `{"arguments":{}}` (default applies) and `{"arguments":{"filter":null}}` both succeed without a filter node; drop the nullability and default when the argument is mandatory.

For a rule that spans arguments or needs services, register a `QueryValidator`:

```kotlin
@Component
class DispatchSearchWindow : QueryValidator {
    override val queryName = FullyQualifiedQueryName("com.example.shipping.DispatchSummary.between")

    override suspend fun validate(request: QueryRequest, context: QueryContext): List<ValidationResult> =
        if (request.arguments.containsKey("from") && !request.arguments.containsKey("to")) {
            listOf(ValidationResult.error("Supply an end date with a start date.", listOf("to")))
        } else {
            emptyList()
        }
}
```

The name is the read model's qualified class name plus the query method. `queryName = null` applies the validator to every query. `request.arguments` holds only supplied arguments, so `containsKey` separates omission from an explicit null.

## Constraint annotations

Add a Jakarta provider such as `spring-boot-starter-validation`; Arc then validates commands and supplied query arguments with the host's validator. Target the field in constructor properties, and cascade into nested models with `@Valid`.

```kotlin
data class Parcel(
    @field:NotNull @field:Positive @field:Max(50) val weight: Double?,
    @field:Pattern(regexp = "^[A-Z]{3}-\\d{4}$") val label: String?,
    @field:Phone val contactPhone: String?
)

@Command
data class Dispatch(
    @field:NotBlank @field:Size(max = 80) val destination: String?,
    @field:Valid val parcels: List<Parcel>
) {
    fun handle() { /* ship */ }
}
```

Constraints can also sit directly on Kotlin query-method parameters. A constraint on an omitted defaulted parameter is not evaluated. Annotations and shared rules on one member conjoin, so do not duplicate a check in both forms.

## Server-only validators

Register each as a Spring bean; `@Order` or `Ordered` controls sequence. Return an empty list for acceptable input.

```kotlin
@Component
class DispatchCapacity(private val depots: DepotDirectory) : CommandValidator<Dispatch> {
    override val commandType = Dispatch::class.java

    override suspend fun validate(command: Dispatch, context: CommandContext): List<ValidationResult> {
        val depot = depots.find(context.tenantId, command.destination)
            ?: return listOf(ValidationResult.error("Unknown depot.", listOf("destination")))
        return if (depot.accepting) emptyList()
        else listOf(ValidationResult.warning("The depot is near capacity.", listOf("destination")))
    }
}

@Component
class ParcelLabelling : ModelValidator<Parcel> {
    override val modelType = Parcel::class.java

    override suspend fun validate(model: Parcel, context: ModelValidationContext): List<ValidationResult> =
        if (context.queryContext == null && model.label == null && (model.weight ?: 0.0) > 20) {
            listOf(ValidationResult.error("Heavy parcels need a label.", listOf("label")))
        } else {
            emptyList()
        }
}
```

A `ModelValidator` matches the exact runtime class wherever it occurs. Return members relative to the node (`label`); Arc prefixes the path. Read `context.memberPath` instead of hard-coding where the model sits, and do not retain the context after the call. Resolve an operation-scoped dependency with `context.serviceResolver.resolve(DepotDirectory::class.java)`, which may return null.

For a policy across many artifacts, implement `CommandFilter` or `QueryFilter` (`suspend fun execute(context)`), return a successful result for artifacts the policy does not concern, and order beans with Spring ordering. `AuthorizationCommandFilter` and `AuthorizationQueryFilter` run before all other filters. The built-in validation filters carry no explicit order, so a command gate that must never be waived needs an `@Order` value below `Ordered.LOWEST_PRECEDENCE` to run before them: a command filter that returns any finding, even a warning that is then dropped, stops every later command filter. A complete command filter is shown in `cratis-arc-declare-command`; access filters belong in `cratis-arc-authorize-request`.

## Concepts and exclusions

```kotlin
@Component
class DepotCodeRules : FundamentalsConceptValidator<DepotCode> {
    override val conceptType = DepotCode::class.java

    override fun validate(concept: DepotCode) =
        if (concept.value().isBlank()) listOf(ValidationResult.error("Supply a depot code.")) else emptyList()
}

@Configuration
class ValidationExclusions {
    @Bean
    fun importedDepotCode() = ConceptValidationExclusion(ImportedDispatch::class.java, "depot")
}

data class ImportedDispatch(val depot: DepotCode, @IgnoreValidation val legacy: LegacyPayload?)
```

- The concept rule runs for every `DepotCode` in a command or supplied query argument, with the finding at the owning member. `ConceptValidator` has the same shape for concepts on Arc's deprecated concept interface.
- The exclusion names one direct public property, typed as a concept, of that exact runtime owner class; an inherited property qualifies. Registering a base class does not cover its subclasses, and a dotted path or collection element does not match.
- `@IgnoreValidation` also accepts `@field:` and `@get:` targets. It has no class, constructor-parameter or query-parameter form.
- With a custom Jakarta factory, expose `IgnoreValidationValidator.fromFactory(factory)` as the `Validator` bean and keep the factory alive.

## Findings, severity and preflight

`ValidationResult.information`, `.warning` and `.error` take a message and optional `members`, `state`, `reason` and `reasonDetail`. Set `reasonDetail` to a stable code the client can branch on.

```kotlin
@Command
@TreatWarningsAsErrors
data class CloseManifest(val manifest: String) { fun handle() {} }

@Command
@AllowCallerValidationSeverity(maximum = ValidationResultSeverity.Error)
data class PreviewImport(val source: String) { fun handle() {} }

class ManifestLocked(override val validationResults: List<ValidationResult>) :
    RuntimeException("manifest locked"), ValidationFailure
```

- `POST <command route>/validate` returns the same findings without invoking `handle`.
- Without the header only errors block and nonblocking findings are dropped. To show warnings, a caller sends `X-Allowed-Severity: Information` (they then block and are returned) and resends without it once the user accepts. `PreviewImport` lets a caller send `Error` to proceed past errors; `CloseManifest` blocks on warnings whatever the caller sends, header or not. Both annotations also govern queries: put them on the read model (`@TreatWarningsAsErrors` may also go on the query function). Set `cratis.arc.command.ignore-caller-allowed-severity=true` when no client needs the header.
- Throwing `ManifestLocked` from `handle` yields all its findings, whatever their severity, instead of an exception result; the exception message is not sent. Thrown from a command filter, its findings pass through the threshold like any other.
- In process, `commandPipeline.validate(command, options)` runs the same preflight with `CommandExecutionOptions(correlationId, principal, serviceResolver, allowedValidationSeverity = ValidationResultSeverity.Information)`; `QueryExecutionOptions` takes the same `allowedValidationSeverity`. The value is used as is, without the host cap or the two annotations above. Build the options as shown in `cratis-arc-invoke-command`.
- A child run with `CommandExecutionOptions.nested(parentContext)` inherits the parent's threshold. If the child is rejected, fails or is cancelled, the root becomes rollback-only and fails as well.

## Diagnose a missing rule

Read the failing task first; the stage tells what to correct.

- **Dependency extraction, before the compiler plugin runs:** an uncoded Gradle error about missing, unindexed or conflicting declarations. Rebuild the producing library and keep it on both compile and runtime classpaths (`implementation` or `api`, never `compileOnly` or `runtimeOnly` alone).
- **`ARCKSP0308`:** the declaration body is outside the restricted grammar. Reduce it to direct literal chains.
- **`ARCKSP0309`:** unsupported member, rule or bound, a contradiction, a computed accessor or a non-portable pattern. Use an unchanged source-declared member and supported literals, or move the rule to a server-only validator.
- **`ARCKSP0310`:** the dependency index or parser is unavailable. Use the Arc Gradle plugin rather than hand-wired processor arguments, and run the build on a full JDK, not a JRE.
- **`ARCKSP0311`:** `@IgnoreValidation` is on an unsupported or ambiguous target. Move it to a supported member.
- **`ARCKSP0301`:** a mapped constraint carries groups or payload. Remove them or keep the rule server-only.
- **`ARCVALIDATION_GRAPH` at proxy generation:** unsupported shared graph or query transport. Use a concrete final acyclic graph and the QUERY transport, or server-only rules.
- **Startup or registration failure:** runtime rules disagree with compiler metadata, or a shared validator was registered as a bean without its generated contribution. Remove the manual bean and regenerate.
- **Server rejects but the client shows nothing:** set the proxy output directory and regenerate proxies; an unset directory skips generation.

## Not supported in this SDK

- Custom predicates, conditions, cross-member rules and warning or information severity in shared rules: write a `CommandValidator`, `QueryValidator` or `ModelValidator`.
- Dotted or indexed member selectors: declare a validator for the child model.
- A shared card-number rule (`creditCard()` throws): annotate with `@field:CreditCard`, which the server enforces and the generated client omits, or check it in a server-only validator.
- Shared rules on inherited, polymorphic, cyclic or map-held models: use server-only validators.
- Excluding a `ModelValidator` from one occurrence: branch on `context.memberPath` or the originating context inside the rule.
- `ValidationFailure` conversion for queries: validate with a `QueryValidator` before invocation.
