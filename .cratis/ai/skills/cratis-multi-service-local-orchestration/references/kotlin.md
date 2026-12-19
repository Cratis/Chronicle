<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/kotlin.md -->
# Kotlin local multi-service wiring

Read the injected URI and store name from the environment. Create one
`ChronicleClient` with `ChronicleOptions.fromConnectionString(uri)`, then obtain the
service's store with `client.getEventStore(storeName)`. Pass the assigned MongoDB URI
and database to the application's read-model integration only if it queries MongoDB
directly. See `cratis-chronicle-connect-application` for lifecycle, readiness and
certificate configuration.

Not supported in this SDK: defining a Chronicle Aspire resource — use Docker Compose
or have a C# AppHost start the service and inject its addresses.
