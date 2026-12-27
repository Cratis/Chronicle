<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/references/csharp-otlp-export.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# OTLP export in C#

Read this when the Cratis host setup (`AddCratisOpenTelemetry` or `WithCratis`) must send signals to a collector, or when a signal never reaches the collector. It configures the application's exporter, not the collector deployment. For sampling strategy and propagation across services, use `cratis-observability`.

The host setup reads each key from the environment first, then from the application's configuration under the same key. For every key with a per-signal form, the per-signal value wins over the shared one. Export is opt-in. A signal exports only when it has a shared or signal-specific endpoint and, if its exporter-selection key is set, that key includes `otlp`.

| Key | Effect |
| --- | --- |
| `OTEL_SERVICE_NAME` | Resource `service.name`. Wins over the configured service-name fallback and over `service.name` in the resource attributes |
| `OTEL_RESOURCE_ATTRIBUTES` | Comma-separated `key=value` resource attributes; values are URL-decoded |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Shared absolute `http` or `https` endpoint for traces, metrics and logs |
| `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, `OTEL_EXPORTER_OTLP_METRICS_ENDPOINT`, `OTEL_EXPORTER_OTLP_LOGS_ENDPOINT` | Per-signal endpoint, used exactly as given; overrides the shared endpoint |
| `OTEL_EXPORTER_OTLP_PROTOCOL` and the per-signal `OTEL_EXPORTER_OTLP_<SIGNAL>_PROTOCOL` | `http/protobuf` selects HTTP; any other value selects gRPC |
| `OTEL_EXPORTER_OTLP_HEADERS` and the per-signal form | Exporter headers, usually credentials |
| `OTEL_EXPORTER_OTLP_TIMEOUT` and the per-signal form | Export timeout in milliseconds; only a positive value applies |
| `OTEL_EXPORTER_OTLP_COMPRESSION` and the per-signal form | `gzip` or `none`; other values keep the exporter's default |
| `OTEL_TRACES_EXPORTER`, `OTEL_METRICS_EXPORTER`, `OTEL_LOGS_EXPORTER` | Comma-separated exporter names; when set, the signal exports only if the list contains `otlp` |
| `OTEL_TRACES_SAMPLER` | `always_on`, `always_off`, `traceidratio`, or one of them prefixed with `parentbased_`; wins over a sampler set in `ConfigureTracing`; other values keep the SDK's sampler |
| `OTEL_TRACES_SAMPLER_ARG` | Ratio from 0 to 1 for `traceidratio`; any other value fails at startup |
| `OTEL_PROPAGATORS` | Comma-separated `tracecontext` and `baggage` (both by default) or `none`; other names are ignored, so a list without `tracecontext` stops trace context. Not a blanket switch: see Propagation |
| `OTEL_SDK_DISABLED` | `true` turns every OpenTelemetry provider in the service collection into a no-op, including providers added after the Cratis setup |
| `OTEL_METRIC_EXPORT_INTERVAL`, `OTEL_METRIC_EXPORT_TIMEOUT` | Metric reader interval and timeout in milliseconds (60000 and 30000 unless set), used when metrics export. The interval applies only when positive; the timeout accepts zero |
| `OTEL_BLRP_MAX_QUEUE_SIZE`, `OTEL_BLRP_MAX_EXPORT_BATCH_SIZE`, `OTEL_BLRP_SCHEDULE_DELAY`, `OTEL_BLRP_EXPORT_TIMEOUT` | Log batch processor; positive values only, and the batch size never exceeds the queue size |

`<SIGNAL>` is `TRACES`, `METRICS` or `LOGS`.

## Behavior to rely on

- With `http/protobuf`, the shared endpoint gains `/v1/traces`, `/v1/metrics` or `/v1/logs` per signal. A per-signal endpoint is used as given, so include that path yourself.
- An enabled endpoint that is not an absolute `http` or `https` address fails at startup, naming the offending key. Treat that failure as a configuration error, not a collector outage.
- A shared endpoint enables all three signals. For trace-only export, set only `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`.
- Exporter headers carry credentials. Supply them through the deployment's secret mechanism, never in code, snippets or committed configuration.
- Configure telemetry with these standard keys only, so every collector and runtime reads the same settings. Do not invent product-specific variables.
- A service name, version or resource detector the host already configures on the OpenTelemetry resource before the Cratis setup is kept for all three signals. `ServiceName` and `ServiceVersion` fill only what is missing, and `OTEL_SERVICE_NAME` and `OTEL_RESOURCE_ATTRIBUTES` override all of them.

## Propagation

`OTEL_PROPAGATORS` reaches three places differently. Unset, all three keep their defaults.

- **OpenTelemetry propagator**: replaced by the listed propagators; `none` installs an empty one. Code that injects or extracts through the OpenTelemetry API uses it.
- **ASP.NET Core ingress**: incoming requests yield remote trace context only with `tracecontext` and baggage only with `baggage`; `none` wins even beside other names. With `none`, the host's registered `DistributedContextPropagator` also injects nothing for code that resolves it. A `DistributedContextPropagator` the application registered itself is kept unchanged.
- **Outgoing `HttpClient` calls**, including gRPC and the Chronicle client: unchanged. They inject through `DistributedContextPropagator.Current` or the handler's `SocketsHttpHandler.ActivityHeadersPropagator`, so trace context still leaves the process with `none`. To stop that, set either one to `DistributedContextPropagator.CreateNoOutputPropagator()` before the clients are created.

## When a signal is missing

Check in this order and stop at the first mismatch:

1. The instrument's scope name is subscribed. Application scopes are not covered by `Cratis.*`.
2. `OTEL_SDK_DISABLED` is not `true`.
3. The sampler keeps the span. With a parent-based sampler, an upstream decision not to sample drops the whole downstream trace.
4. The signal has an endpoint, and its exporter-selection key, if set, includes `otlp`.
5. The protocol matches the collector's listener: gRPC by default, `http/protobuf` for HTTP.
6. Only then, the collector itself.
