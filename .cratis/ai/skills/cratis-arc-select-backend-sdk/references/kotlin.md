<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/kotlin.md -->
# Prove a Kotlin command through Spring MVC

## Contents

- Configure the module
- Bind the command
- Exercise the HTTP contract
- Not supported in this SDK

Use Arc in the Kotlin/JVM service that owns the operation. A Kotlin caller of another service should use that service’s HTTP contract, not register its command locally. Names below are illustrative.

## Configure the module

Use a Spring Boot MVC module. The default path is the `io.cratis.arc` Gradle plugin: it applies Kotlin/JVM and KSP and adds the Arc runtime and its processor, which generates the command and query adapters at compile time. Resolve the plugin from Maven Central in `pluginManagement.repositories`, and use one Arc release for the plugin and the starter.

```kotlin
plugins {
    id("io.cratis.arc") version "<arc-version>"
    kotlin("plugin.spring") version "<kotlin-version>"
    id("org.springframework.boot") version "<spring-boot-version>"
    id("io.spring.dependency-management") version "<dependency-management-version>"
}

repositories { mavenCentral() }

cratisArc {
    moduleName.set("TaskApplication")
    endpoints { segmentsToSkip.set(2) }
}

dependencies {
    implementation("io.cratis:arc-spring-boot-starter:<arc-version>")
    implementation("org.springframework.boot:spring-boot-starter-webmvc")
}
```

`cratisArc.endpoints` is the build-time route convention and `cratis.arc.endpoints.*` is the runtime one; they must agree, or startup fails with an endpoint-options mismatch naming the setting. Set the same skip in `application.properties`:

```properties
cratis.arc.endpoints.segments-to-skip-for-route=2
```

Only when the plugin cannot be used: apply Kotlin/JVM and KSP yourself, add `implementation("io.cratis:arc:<arc-version>")` and `ksp("io.cratis:arc-ksp:<arc-version>")`, and set `ksp { arg("arc.moduleName", "TaskApplication") }`; the Spring property then carries the route convention alone.

## Bind the command

Put the application class in package `example` and the feature in `example.tasks`, so Spring scans the feature package:

```kotlin
package example.tasks

import io.cratis.arc.artifacts.Command
import io.cratis.arc.artifacts.FromServices
import io.cratis.arc.artifacts.ReadModel
import io.cratis.arc.authorization.AllowAnonymous
import io.cratis.arc.commands.CommandContext
import io.cratis.arc.commands.CommandValidator
import io.cratis.arc.queries.Path
import io.cratis.arc.results.ValidationResult
import java.util.UUID
import java.util.concurrent.ConcurrentHashMap
import org.springframework.stereotype.Component
import org.springframework.stereotype.Repository

@Repository
class TaskRepository {
    private val tasks = ConcurrentHashMap<String, TaskView>()
    fun create(title: String): TaskView =
        TaskView(UUID.randomUUID().toString(), title.trim()).also { tasks[it.id] = it }
    fun all(): List<TaskView> = tasks.values.sortedBy(TaskView::title)
}

data class TaskCreated(val id: String, val title: String)

@Command
@AllowAnonymous
data class CreateTask(val title: String) {
    fun handle(repository: TaskRepository): TaskCreated {
        val task = repository.create(title)
        return TaskCreated(task.id, task.title)
    }
}

@Component
class CreateTaskValidator : CommandValidator<CreateTask> {
    override val commandType: Class<CreateTask> = CreateTask::class.java

    override suspend fun validate(command: CreateTask, context: CommandContext): List<ValidationResult> =
        if (command.title.isBlank()) listOf(ValidationResult.error("A task title is required.", listOf("title")))
        else emptyList()
}

@ReadModel
@AllowAnonymous
data class TaskView(val id: String, val title: String) {
    companion object {
        @JvmStatic
        @Path("/api/tasks")
        fun all(@FromServices repository: TaskRepository): List<TaskView> = repository.all()
    }
}
```

The JSON supplies `title`; Spring supplies the repository bean, and the validator bean rejects a blank title before `handle` runs. The returned value is the client reply. No controller is required. Command and read-model types must be public top-level declarations, and their invocation methods must be public. A model mistake surfaces as an `ARCKSP` compiler error. `@AllowAnonymous` is for this local proof and does not bypass a host security chain: in a real feature keep the service’s authorization policy and send the required credentials.

Start the `@SpringBootApplication` class with `runApplication<TaskApplication>(*args)` via `./gradlew bootRun`.

## Exercise the HTTP contract

A conventional route is the `api` prefix, the package segments left after the skip, and the kebab-case command name. With the skip of 2 above, `example.tasks.CreateTask` is served at `/api/create-task`; with no skip it would be `/api/example/tasks/create-task`. An explicit query `@Path` is used verbatim. With `curl`, `-d` selects POST and `-i` shows the status alongside the envelope.

```sh
base=http://localhost:8080/api
json='Content-Type: application/json'
curl -si "$base/create-task" -H "$json" -d '{"title":"Check the pump"}'
curl -si "$base/create-task" -H "$json" -d '{"title":""}'
curl -si -X QUERY "$base/tasks" -H "$json" -d '{"arguments":{}}'
```

On a fresh host, check HTTP 200, `isSuccess: true`, a string `response.id` and the submitted `response.title` for the first POST. For the second, check HTTP 400, `isSuccess: false` and `title` in `validationResults[0].members`. Check that `data` in the query result contains the first task and no second task. To test only validation, POST the same JSON to the command route suffixed with `/validate`; this does not run the handler. For a 404, compare the package, the skip in both places and generation output before changing the request. For a shared client, repeat the wire checks against every owning host’s actual route, not just this mapping.

## Not supported in this SDK

- Inferring durable persistence or an event append from a successful reply: verify the record independently in the configured persistent store, or read the expected event from the owning event store. Querying this in-memory repository proves only that the running process changed state. Use `cratis-chronicle-select-client` for event-store client selection.
