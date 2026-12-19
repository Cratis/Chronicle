<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/elixir.md -->
# Elixir local multi-service wiring

Pass the injected kernel URI as `:connection_string` and the service's own store
as `:event_store` to the supervised `Cratis.Chronicle.Client`. Configure the service's
MongoDB URI and database separately if it reads MongoDB directly. See
`cratis-chronicle-connect-application` for supervision, readiness and certificate
configuration.

Not supported in this SDK: defining a Chronicle Aspire resource — use Docker Compose
or have a C# AppHost start the service and inject its addresses.
