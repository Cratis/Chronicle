<!-- cratis-ai-managed: skills/cratis-code-review/references/kotlin.md -->
# Kotlin review checklist

Use for Kotlin/JVM applications using Arc or Chronicle. Consume the project's authorized Gradle compile (including KSP) and test results; use kernel-backed evidence for behavior the test double cannot prove. Slice and member names are illustrative.

## Application architecture

- **Commands:** a model-bound `@Command` has a public instance `handle`. Put data preparation in `provide`, which runs after authorization and validation; verify that `handle` consumes the prepared value rather than reading it again. `/validate` does not invoke `provide` or `handle`.
- **Authorization:** verify effective command and query authorization. An operation-level declaration replaces artifact-level authorization, so check the specific method rather than relying on the class annotation.
- **No declaration:** with no authorization annotation, the built-in evaluator still requires a signed-in caller. A public operation needs `@AllowAnonymous`; flag one that is public only by assumption.
- **Refusals:** an exception that implements `ValidationFailure` becomes a validation result for the caller; any other throw is an unexpected-error outcome. Check that expected business refusals use the former.
- **Queries:** declare a `@ReadModel` and expose queries on its companion with `@JvmStatic`; separate route arguments from `@FromServices` dependencies. For an authorized, provider-paged selection, return `QueryPage` with the already-paged items and total; arrays do not receive automatic sorting or paging.
- **Live queries:** use `Flow` for streaming and `StateFlow` when a snapshot needs a current value. Check that subscription and delivery do not expose another tenant's data, including after membership changes.
- **Generated adapters:** KSP owns the transport metadata and adapters. Check diagnostics for handler or parameter shape (`ARCKSP0102`–`0105`), ambiguous key (`ARCKSP0106`), ambiguous client response (`ARCKSP0109`), and conflicting query routes or names (`ARCKSP0206`/`0207`). Correct the declarations, not the generated files.

## Code analysis

Use the authorized Arc KSP output to identify what was checked. Errors prevent adapter and manifest generation; warnings still need review on changed code. IDs below use the `ARCKSP` prefix.

- **Setup:** `0001` invalid processor configuration; `0002` unresolved declaration; `9999` an unclassified processor error, not a source-level rule to suppress.
- **Build:** the `io.cratis.arc` Gradle plugin enables KSP and treats compiler warnings as errors. Treat a build that disables either, or suppresses an `ARCKSP` error, as a finding.
- **Command:** `0100` missing command annotation (warning), `0101` unsupported declaration, `0102` invalid handler, `0103` invalid preparation method, `0104` unsupported parameter, `0105` unsupported return, `0106` ambiguous key, `0107` unused prepared value (warning), `0108` contradictory access policy, `0109` ambiguous response, `0110` invalid event routing metadata.
- **Query:** `0200` unsupported read model, `0201` invalid method, `0202` ambiguous overload, `0203` unsupported parameter, `0204` unsupported return, `0205` transport/result mismatch, `0206` ambiguous or duplicate route, `0207` duplicate qualified name, `0208` invalid infrastructure parameter, `0209` unsupported Kotlin default parameter, `0210` invalid host adapter.
- **Contracts:** `0300` unsupported proxy model shape, `0301` invalid Jakarta validation metadata, `0302` ambiguous or unprovable enum wire value, `0303` missing derived type ID, `0304` unsupported derived declaration, `0305` concrete polymorphic base used as a property, `0306` unsupported export target, `0307` unsupported identity details provider, `0308` unsupported fluent validator, `0309` invalid fluent rule, `0310` missing or conflicting fluent metadata, `0311` unsupported or ambiguous ignored validation member.
- **Interop:** `0400` Java/Kotlin interoperability hazard (warning).
- **detekt:** `arc-detekt` `WriteToReadModel` reports read-model writes; evidence comes from `detektMain`, not `detekt`.

## Decision safety

- **Appends:** return a registered `@EventType` value to append to the command-key source. Verify each `EventForEventSourceId` override and the source/stream metadata it inherits. Returned facts are server-consumed, not client responses.
- **Concurrency:** for an explicit guarded batch use `eventsWithConcurrencyScopes`, carrying the tail of the scope that governed the decision. It requires at least one event and rejects different scopes for the same source label. Establish that a competing append refuses the stale write; reloading only the tail after deciding does not protect the decision.
- **Completion:** in Spring's Chronicle transaction, the outermost successful command execution commits the staged events for one store; a failed nested execution can prevent that commit even if the root disregards its result. Do not claim a single atomic transaction spanning Chronicle and a local database.
- **Observation:** preserve serialized event identity and explicit observer identity; consider rebuild and recovery separately. `@OnceOnly` skips replay, not all duplicate deliveries; `@StartAtTail` concerns first registration, not replay safety.
- **Registration:** Chronicle has no compile-time analyzer here. A reactor or reducer that fails to start surfaces as `ArtifactRegistrationFailed` and as a line on standard error; `awaitRegistration()` waits for the first attempt, so returning normally does not prove registration succeeded. Look for startup evidence, not only a clean compile.

## Specifications

- **Pipeline evidence:** use `CommandScenario` with the generated `ArcArtifactModule`; `withReadModelForKey` exercises the actual lookup key. For example, a rejected depot reassignment should satisfy `shouldHaveValidation(member = "depotId")` and append nothing. Use the reason or the returned validation's `reasonDetail` to distinguish a particular refusal when the member is shared. `shouldBeInvalid()` alone does not distinguish two authored rules and rejects dependency-only evidence.
- **Not supported in this SDK:** the standalone Chronicle `EventScenario` and reducer `ReadModelScenario` do not run kernel constraints, concurrency checks, projections, observation or replay. Use a real kernel for those assertions; simulated failures can still establish how Arc handles a rejection.
