---
applyTo: "**/*.java"
paths:
  - "**/*.java"
---
<!-- cratis-ai-managed: harnesses/copilot/instructions/java.instructions.md -->
<!-- cratis-ai: generated Copilot instructions. Do not edit; rules/ is the source. -->

# Java conventions

Use idiomatic Java for Java callers. For Arc or Chronicle SDK choices use **cratis-arc-select-backend-sdk**.

- Four spaces, sorted explicit imports, one public top-level type per matching file, opening braces on the declaration line. Use PascalCase types, camelCase members and American English. Name new interfaces for their role, not with an `I` prefix; preserve published names.
- Prefer records for immutable values, compact constructors for invariants, and sealed interfaces for closed variants with different data. Make classes final unless designed for extension; favor composition and constructor injection. Document public API contracts in Javadoc.
- Prefer non-null inputs. Return `Optional<T>` for ordinary absence rather than using it as a field or parameter. Verify nullability at Java–Kotlin and generated contract boundaries.
- Return `CompletionStage<T>` from asynchronous Java APIs. Compose stages without blocking and use a caller-owned executor when an executor is needed. Return actionable command refusals through validation rather than treating them as exceptions.
- Use host logging at the handling boundary. Keep compiler warnings enabled and run the repository's Gradle or Maven check. Use JUnit Jupiter in JVM suites; test Java-facing contracts from Java, not only from Kotlin.
