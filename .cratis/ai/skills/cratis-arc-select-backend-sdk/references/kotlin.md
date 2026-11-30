<!-- cratis-ai-managed: skills/cratis-arc-select-backend-sdk/references/kotlin.md -->
# Kotlin: create a task in Spring Boot

For a Kotlin/JVM Spring Boot module use JDK 17. Use the sample’s Gradle wrapper and its KSP-generated adapters. Start with the in-memory profile; Chronicle is a separate integration, not required to return a task.

Download the latest source release from the [Arc.Kotlin Releases page](https://github.com/Cratis/Arc.Kotlin/releases/latest). From the extracted repository root, run `./gradlew :Samples:Kotlin:SpringBoot:bootRun`. `@Command` marks a data class. Its `public fun handle(repository: TaskRepository): Pair<TaskCreated, TaskCreationHandled>` calls `repository.create(title)`.

In a second terminal:

```sh
curl -sS localhost:8080/api/create-task -H 'Content-Type: application/json' -d '{"title":"Try Arc"}'
curl -sS -X QUERY localhost:8080/api/tasks -H 'Content-Type: application/json' -d '{"arguments":{}}'
```

Expect the created task ID and title in `response`, then the same task in `data`. These routes are configured for the samples' packages. If the command route is missing in your app, use the generated manifest to confirm command discovery. For the URL, verify the effective POST mapping in the running Spring host: Arc derives the path from the host's endpoint options.
