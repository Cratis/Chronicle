<!-- cratis-ai-managed: skills/cratis-fundamentals-type-discovery/references/kotlin.md -->
# Type discovery in Kotlin

Not supported in this SDK: the Cratis type universe, implementation sets and naming-convention binding. In a Spring Boot host, use Spring's component scanning instead. Without Spring, pass the list to the consumer's constructor yourself.

Names in the example are illustrative.

```kotlin
interface ExportFormat {
    fun canHandle(mediaType: String): Boolean
    fun render(summary: Summary): String
}

@Component
class CsvExportFormat : ExportFormat { /* ... */ }

@Component
class Exporter(private val formats: List<ExportFormat>) {
    fun export(summary: Summary, mediaType: String): String {
        val matches = formats.filter { it.canHandle(mediaType) }
        return when (matches.size) {
            1 -> matches.single().render(summary)
            0 -> throw UnsupportedMediaType(mediaType)
            else -> throw AmbiguousExportFormat(mediaType)
        }
    }
}
```

- Annotate each implementation with `@Component` inside a scanned package. Spring injects every bean of the contract into the `List`.
- Spring beans are singletons by default, unlike the transient default in C#. Use `@Scope` when an implementation must not be shared.
- Do not rely on list order unless the implementations declare `@Order`.
