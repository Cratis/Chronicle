<!-- cratis-ai-managed: skills/cratis-arc-validation-kotlin/references/server-validators.md -->
# Run imperative validators on the server

## Server-only validators

### `CommandValidator<T>`

This example assumes the slice’s existing `CreateTask` command.

```kotlin
import io.cratis.arc.commands.CommandContext
import io.cratis.arc.commands.CommandValidator
import io.cratis.arc.results.ValidationResult
import org.springframework.stereotype.Component

@Component
class CreateTaskValidator : CommandValidator<CreateTask> {
    override val commandType = CreateTask::class.java

    override suspend fun validate(command: CreateTask, context: CommandContext): List<ValidationResult> =
        if (command.title.isBlank()) {
            listOf(ValidationResult.error("A task title is required.", listOf("title")))
        } else {
            emptyList()
        }
}
```

Register a Spring bean; `POST <command-route>/validate` runs the same
pipeline without invoking `handle`. `ValidationResult.information` /
`.warning` / `.error` are static factories naming severity, members, state,
reason, and reason detail — Java reads them the same way. Without an explicit
threshold, only errors block execution; add `@TreatWarningsAsErrors` to make
`Information` the nonblocking ceiling, so warnings and errors both block.
For HTTP, `X-Allowed-Severity` requests how much validation severity may pass.
Spring Boot caps caller tolerance at `Warning` by default. `@AllowCallerValidationSeverity`
can replace the host cap for a class, but cannot weaken `@TreatWarningsAsErrors`
or override a host that ignores the header. Never make access checks or
invariants caller-waivable.

Java implementations use `BlockingCommandValidator`/`AsyncCommandValidator`
with the matching `*Adapter`, published as an ordinary `CommandValidator`
Spring bean — there is no second Java-specific discovery mechanism.

### `QueryValidator` — request-based, not generic

A query validator receives `QueryRequest` and `QueryContext`, not a typed
command-style model. `queryName = null` matches every query; set a
`FullyQualifiedQueryName` to restrict it to one query.

```kotlin
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import io.cratis.arc.queries.FullyQualifiedQueryName
import io.cratis.arc.queries.QueryContext
import io.cratis.arc.queries.QueryRequest
import io.cratis.arc.queries.QueryValidator
import io.cratis.arc.results.ValidationResult
import org.springframework.stereotype.Component

@Component
class TaskQueryValidator : QueryValidator {
    override val queryName = FullyQualifiedQueryName("example.tasks.TaskView.search")

    override suspend fun validate(request: QueryRequest, context: QueryContext): List<ValidationResult> =
        if (request.arguments["title"] == "") {
            listOf(ValidationResult.error("A task title is required.", listOf("title")))
        } else {
            emptyList()
        }
}
```

Use the exact generated fully qualified name of the target query. This example
rejects an explicitly empty title; add an absence rule only if omission is invalid.

## Order of execution

Typed `CommandValidator` and request-based `QueryValidator` rules run once, before the shared
model/concept traversal. A separately registered `ModelValidator` for the
command's own class is a distinct rule that also runs once at the root.
Cancellation from any validator — a concept validator, a Kotlin property
getter, a Java record accessor — propagates through execution and marks a
cancelled nested command's root rollback-only. An ordinary thrown exception
from a validator becomes safe `validatorFailed` feedback instead, not an
exception result; it is not silently skipped.
