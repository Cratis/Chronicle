---
applyTo: "**/*.kt,**/*.kts"
paths:
  - "**/*.kt"
  - "**/*.kts"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/kotlin.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Kotlin conventions

Use idiomatic Kotlin and Spring Boot wiring. For Cratis SDK choices use **cratis-arc-select-backend-sdk**.

- Four spaces, sorted explicit imports, trailing commas in multiline lists, one public top-level declaration per matching file. Use role-based names and American English. Keep implementation details `private` or `internal`; verify that declarations discovered by KSP have the visibility the generator requires.
- Prefer immutable `data class` values, sealed hierarchies for variants with distinct data, and composition. Keep invariants in the owning type. Prefer non-null types and check collection element nullability at generated contract boundaries.
- Use `suspend` APIs with caller-owned structured concurrency. Propagate cancellation and request context; use `NonCancellable` only for required suspending cleanup. Use `ThreadContextElement` only to bridge a truly thread-bound API. Do not use `GlobalScope`.
- Expose a `CompletionStage` bridge for asynchronous Java callers when needed. Choose `@JvmStatic`, `@JvmOverloads` and `@JvmName` only for real Java call sites; compile those call sites to verify the surface. Prefer standard collection interfaces.
- Use constructor injection; make replaceable Spring defaults conditional on a missing bean. Document public contracts with KDoc, use host logging at the handling boundary, and report actionable command refusals through validation.
- Run the repository's Gradle checks. Keep `allWarningsAsErrors` enabled where configured and use JUnit Jupiter. Cover a Java-facing contract from Java as well as Kotlin.
