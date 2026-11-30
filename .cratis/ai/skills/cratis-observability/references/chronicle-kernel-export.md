<!-- cratis-ai-managed: skills/cratis-observability/references/chronicle-kernel-export.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Chronicle kernel export

The kernel is configured separately from the application: application telemetry setup does not export kernel signals.

## Export

Configure `OTEL_EXPORTER_OTLP_ENDPOINT` on the kernel for the chosen collector, then confirm `service.name=Chronicle` in the backend. The kernel subscribes to `Cratis.Chronicle`, `Microsoft.Orleans`, and `Grpc.AspNetCore.Server` meters and to the `Cratis.Chronicle` activity source. Outbound gRPC tracing is opt-in (`Cratis__Chronicle__Telemetry__GrpcClientTracing=true`). The kernel's per-instrument cardinality limit is 500; look for overflow before assuming that a missing scope has no data.

Event source ids are sent as `cratis.eventsource.id` by default (`Raw`). If the backend does not need those ids, set `Cratis__Chronicle__Telemetry__EventSourceIdTracing=Omitted`. Choose `Hashed` when the same id must remain searchable without exposing its raw value. Supply `Cratis__Chronicle__Telemetry__EventSourceIdHashKey` from a secret store (at least 32 characters); use the same key in each client and kernel that must agree. These options do not redact logs.

## Observer failure metrics

Counters on the `Cratis.Chronicle` meter: `chronicle-observer-partitions-failed`, `chronicle-observer-partition-retry-attempts`, `chronicle-observer-partitions-quarantined`, `chronicle-observer-quarantined`. Each carries only `EventStore`, `Namespace`, `ObserverId` and `EventSequenceId`, never a partition or event source id. A healthy observer has no series until its first failure, so alert on increase and never depend on seeing a `0` first. Prometheus names depend on backend translation: check the exposed name before writing a query.

## Local viewer

The Aspire dashboard image `mcr.microsoft.com/dotnet/aspire-dashboard` serves its UI on 18888 and receives OTLP/gRPC on container port 18889, published as 4317. Run it as a service in a local compose file or with the container runtime, mapping host 18888 to 18888 and host 4317 to container 18889, and pin the image tag you trust. Its anonymous-access setting is for local machines only; never publish its ports.

```shell
OTEL_EXPORTER_OTLP_ENDPOINT=http://localhost:4317 dotnet run
```
