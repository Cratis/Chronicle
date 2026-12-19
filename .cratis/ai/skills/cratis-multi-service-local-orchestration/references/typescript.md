<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/typescript.md -->
# Node server local multi-service wiring

Arc's configuration loader reads `Cratis__Chronicle__ConnectionString`,
`Cratis__Chronicle__EventStore` and, when using its MongoDB integration,
`Cratis__MongoDB__Server` and `Cratis__MongoDB__Database`. Give each service its own
store and database, not its own local kernel.

Using Chronicle without Arc, read the local URI and store from the environment.
Construct `ChronicleClient` with `ChronicleOptions.fromConnectionString(uri)` and
await `client.getEventStore(storeName)` for the service's store. Keep the server
client out of browser code. See `cratis-chronicle-connect-application` for lifecycle
and certificate configuration.

Not supported in this SDK: defining a Chronicle Aspire resource — use Docker Compose
or have a C# AppHost start the Node service and inject its addresses.
