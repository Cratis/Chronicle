<!-- cratis-ai-managed: skills/cratis-specifications-isolate-behavior/references/kotlin.md -->
# Isolate behavior in Kotlin

Not supported in this SDK: Cratis Specifications lifecycle and assertions — use the project's test runner for direct logic. Call the function or validator directly, await suspend work before asserting, and check the returned value or the stable reason for rejection.

If the proof depends on the Arc pipeline instead, use `CommandScenario`, `QueryScenario` or `ObservableQueryScenario` from `io.cratis:arc-testing`. These exercise the real pipeline in process without starting Spring Boot. See `cratis-specifications-exercise-backend` for pipeline scenarios.
