<!-- cratis-ai-managed: skills/cratis-multi-service-local-orchestration/references/csharp.md -->
# C# local multi-service wiring

## Aspire AppHost

Use the [Aspire walkthrough](csharp-aspire.md) to wire the shared kernel and
per-service addresses, keep host-process ports distinct, and gate startup on readiness
when needed. For services started outside the AppHost, use the Docker Compose reference
in the skill and keep the same store and read-model database settings.

## Public contracts and private implementation

Put a producer's public event records in a separate contracts project (for example,
`Ordering.Contracts`), referenced by both its host and the consumers. Do not reference
the producer host from a consumer. Keep commands, observers and private event types
in their own service, outside the contracts project.

In the contracts project, identify the owning store once:

```csharp
using Cratis.Chronicle.Events;

[assembly: EventStore("Ordering")]
```

The assembly marker applies to event types declared in that assembly. A type-level
`EventStore` overrides it. When the producer connects to the named store, the matching
marker makes those event types public. In a consumer, an observer handling those types
subscribes to that producer's inbox route; do not mix stores in one observer. The marker
does not set the host's own `Cratis__Chronicle__EventStore` or replace the producer's
outbox and consumer's store-subscription setup. Use `cratis-chronicle-publish-contract`
for that event flow.
