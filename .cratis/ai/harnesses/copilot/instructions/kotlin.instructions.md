---
applyTo: "**/*.kt,**/*.kts"
paths:
  - "**/*.kt"
  - "**/*.kts"
audience: public
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/kotlin.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Kotlin conventions

Write idiomatic Kotlin with Spring Boot wiring and follow `.editorconfig`. `cratis-arc-select-backend-sdk` chooses the Cratis SDK; `cratis-arc-testing-kotlin` teaches specs.

- Outside a slice file (see `vertical-slices`), keep one public top-level declaration per file, named for the domain in American English. Name a new interface for its role without an `I` prefix unless the module already uses one, and never rename a published interface such as `IChronicleClient` or `IEventStore`: callers bind to it.
- Use `data class` with `val` properties for values, events and DTOs, and sealed hierarchies for closed results. Never make a service a `data class`: generated `copy`, `equals` and `componentN` expose its collaborators.
- Prefer non-null types. State explicit types at Java boundaries so platform nullability never leaks, and check element nullability at generated contract boundaries. Use `require` for invalid input and `check` for invalid state, and `requireNotNull` or `checkNotNull` instead of `!!` or a manual null check, so the failure says what was missing.
- Keep concurrency structured and caller-owned: propagate cancellation and request context, never use `GlobalScope` or a per-operation scope, and allow `runBlocking` only in `main` or a test (`runTest` for coroutines).
- Carry per-call state in a `CoroutineContext` element, never a raw `ThreadLocal`: a coroutine resumes on other threads and the value goes stale. Bridge a thread-bound third-party API with a `ThreadContextElement`.
- Never swallow `CancellationException`. Run cleanup that must finish after cancellation in `withContext(NonCancellable) { … }` and keep everything else cancellable.
- Keep `suspend` off Java-facing APIs. Return a `CompletionStage` built with `scope.future { … }` on a scope the component owns and cancels on shutdown. Add `@JvmStatic`, `@JvmOverloads` or `@JvmName` only for an observed Java need, and compile that Java call site.
- Keep commands, handlers and read models that KSP discovers public; the generator rejects any narrower visibility. Keep other implementation details `private` or `internal`.
- Use constructor injection. Use `@ConditionalOnMissingBean` only for a safely replaceable default, never for a required provider. Report command refusals through validation; add a domain exception only when callers must distinguish it. Log with SLF4J once, where the failure is handled.
- Document public contracts in KDoc.
- Run `./gradlew build` and `./gradlew test` with zero warnings; keep `allWarningsAsErrors` on and fix warnings rather than suppressing them. Use JUnit Jupiter with Kotlin tests in `src/test/kotlin` and Java-consumer tests in `src/test/java`.
