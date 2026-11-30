---
name: cratis-arc-testing-kotlin
description: Use when writing or diagnosing Kotlin or Java Arc pipeline specifications without Spring Boot or a kernel. Not for choosing a standalone Chronicle client (use cratis-chronicle-select-client).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-arc-testing-kotlin/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Specify Arc behavior on the JVM

Use generated artifacts through the real pipelines, not hand-written handlers
that bypass KSP wiring. `arc-testing` needs neither Spring Boot nor Docker.
This is test support, not an alternative production host.

Add `io.cratis:arc-testing` as a Gradle test dependency. Start with
`CommandScenario` for command execution or validation; select a query scenario
only when the behavior depends on the query pipeline.

## Choose the pipeline

| Behavior | Scenario |
| --- | --- |
| Execute or validate a command | `CommandScenario(module, CommandType::class.java)` |
| One-shot query | `QueryScenario<T>` selected by `FullyQualifiedQueryName` |
| Streaming query | `ObservableQueryScenario<T>` with bounded `collect(maximumEmissions, timeoutMillis)` |

Application specs select a generated `ArcArtifactModule`. Manual
`CommandHandler`/`QueryPerformer` constructors are for framework tests.
Arrange services, validators, authorization policies, filters, principal,
tenant and correlation id on the scenario before executing it.

This excerpt assumes the generated `module`, the slice’s command and response
types, and a fake `repository` implementing `TaskRepository`.

```kotlin
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import io.cratis.arc.testing.CommandScenario

val result = CommandScenario(module, CreateTask::class.java)
    .addService(TaskRepository::class.java, repository)
    .execute(CreateTask("Try Arc"))

result.shouldSucceed().shouldHaveResponse(TaskCreated::class.java)
```

Command and one-shot query scenarios perform JSON round trips by default,
including the module's registered derived types. Keep them enabled to exercise
wire behavior. Disable them only for a deliberate pure/in-process assertion;
serialization failures propagate to the test, not a successful result.
Observable scenarios do not perform opening-argument or result-data round trips.

## Pin current state, including absence

- `withReadModel(type, value)` pins a type regardless of command key.
- `withReadModelForKey(type, key, value)` proves key selection too; other keys
  resolve to absence. Scalar keys match concept-wrapped keys after unwrapping.
- A `null` pin is deliberate absence. Required parameters fail with
  `dependencyUnavailable`; Kotlin nullable parameters receive `null`, and
  Java `Optional` parameters receive `Optional.empty()`.
- Pins claim ownership and win over fallback resolvers. Do not mix a global
  pin and keyed pins for the same type. Use `addReadModelResolver` for computed state.

## Assert the rejecting stage

Use positive and negative assertions rather than only `shouldFail()`:
`shouldBeAuthorized`/`shouldBeUnauthorized`, `shouldBeValid`/`shouldBeInvalid`,
`shouldHaveErrors`/`shouldHaveNoErrors`.
`shouldBeAuthorized().shouldBeInvalid()` states that authorization passed and
a validation rule rejected the input.

`CommandScenarioResult.shouldBeInvalid()` fails when all feedback is
`dependencyUnavailable`: that normally means the test forgot a dependency,
not that a rule ran. Pin or register it before asserting the rule. When missing
dependencies are the intended behavior, assert
`shouldHaveValidation(reason = ValidationResultReasons.DEPENDENCY_UNAVAILABLE)`.

`withTenantResolution` takes a resolver and explicit request context on all
three scenarios. The resolved tenant also becomes the namespace unless one is
supplied. Test unresolved and unauthorized tenant selection as well as success;
use `cratis-arc-identity-and-tenancy-kotlin` for the request contract.

## Bound observable specifications

One timeout budget covers opening and collection. Timeout/cancellation
propagates and cancels cooperative upstream work; it is not a successful result.
`maximumEmissions` is a cap, not a required count: a finite stream can finish
empty or early. Chain `shouldHaveEmissionCount(expected)` when count matters.
`addEmissionGuard` supplies per-emission checks; assert opening rejection with
`shouldFail()` and terminal guard denial with `shouldTerminateUnauthorized()`.

Read [JVM scenario variants](references/jvm-scenario-variants.md) when asserting Chronicle appends without a kernel or using Java scenario bridges.

## Verify

- Follow the `for_`/`when_` naming convention.
- Run `./gradlew build` with warnings treated as errors and all affected specs.
- Verify authorization, rejection, absence and failure paths that apply, not
  only a successful response.
- Run real-store integration checks separately when the behavior depends on
  kernel constraints, persistence, transactions or change streams.

For definitions rather than tests, use `cratis-arc-declare-command`,
`cratis-arc-expose-query`, or `cratis-arc-validation-kotlin`.
