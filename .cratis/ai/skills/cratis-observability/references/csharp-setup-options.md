<!-- cratis-ai-managed: skills/cratis-observability/references/csharp-setup-options.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# C# setup options and configuration keys

## Contents

- Entry points
- Options
- Configuration keys
- Sampling and propagation
- Metric views and policies
- Exception logs

Package and namespace: `Cratis.OpenTelemetry`. Names are illustrative.

## Entry points

| Call | Extends | Choose when |
| --- | --- | --- |
| `AddCratisOpenTelemetry(configure?)` | `IHostApplicationBuilder` | Default. Reads `OTEL_*` from the host configuration |
| `WithCratis(configure?)` | `OpenTelemetryBuilder` | The host already calls `AddOpenTelemetry()` and registers no exporter; resolves `IConfiguration` when providers are built |
| `WithCratis(configuration, configure?)` | `OpenTelemetryBuilder` | Telemetry settings live in a separate `IConfiguration`; the application's own configuration is not replaced |
| `AddCratisInstrumentation()` | `TracerProviderBuilder`, `MeterProviderBuilder` | The host owns resource, logging and exporters; only adds `Cratis.*` |

Use exactly one: the first three each register their own OTLP exporter, so pairing them with each other or with `UseOtlpExporter()`/`AddOtlpExporter()` exports twice.

## Options

`CratisOpenTelemetryOptions`, set in the `configure` callback:

| Option | Default | Use when |
| --- | --- | --- |
| `ServiceName` | Entry assembly name, lowercase | Fallback only; `OTEL_SERVICE_NAME` and `service.name` in `OTEL_RESOURCE_ATTRIBUTES` win |
| `ServiceVersion` | Entry assembly informational version | The host versions itself from another source |
| `ConfigureTracing` | none | Add application sources, extra instrumentation packages, or replace the health-path filter |
| `ConfigureMetrics` | none | Add application meters or extra instrumentation |
| `IncludeExceptionDetails` | `false` | Local investigation only; see Exception logs |
| `EnableMetricViews` | `false` | Cratis should own bucket boundaries, tag filtering and series limits |
| `MetricCardinalityLimit` | `2000` | Series per metric stream; applies only with `EnableMetricViews` |
| `SecondsHistogramBoundaries` | `0, 0.005, 0.01, 0.025, 0.05, 0.075, 0.1, 0.25, 0.5, 0.75, 1, 2.5, 5, 7.5, 10` | Other seconds buckets for `Cratis.*` histograms without advice; `null` opts out |
| `MetricPolicies` | empty | Per-instrument `MetricPolicy` keyed by exact, case-insensitive instrument name |

`MetricPolicy`: `TagKeys` (allowed tags; `[]` drops all, `null` keeps all), `Boundaries` (histograms only), `CardinalityLimit` (wins over `MetricCardinalityLimit`).

Callbacks and metric settings are copied at registration. Set everything inside the callback; mutating retained options later changes nothing.

Replacing the health filter (setup otherwise skips `/health`, `/healthz`, `/ready`, `/readyz`, `/readiness` and their child paths):

```csharp
using OpenTelemetry.Trace;

builder.AddCratisOpenTelemetry(options =>
    options.ConfigureTracing = tracing => tracing.AddAspNetCoreInstrumentation(instrumentation =>
        instrumentation.Filter = context => !context.Request.Path.StartsWithSegments("/probes")));
```

## Configuration keys

Each key is read from the environment first, then from host configuration (appsettings works). Empty values count as unset.

| Key | Effect |
| --- | --- |
| `OTEL_SERVICE_NAME`, `OTEL_RESOURCE_ATTRIBUTES` | Resource identity, for example `service.namespace=sales,deployment.environment.name=production`; never tenant |
| `OTEL_EXPORTER_OTLP_ENDPOINT` | Enables export of all three signals |
| `OTEL_EXPORTER_OTLP_{TRACES,METRICS,LOGS}_ENDPOINT` | Enables or overrides one signal; give the full path |
| `..._PROTOCOL` | `grpc` (default) or `http/protobuf`; with HTTP the common endpoint gets `/v1/traces`, `/v1/metrics` or `/v1/logs` appended |
| `..._HEADERS` | OTLP request headers; secrets, so supply from the secret store |
| `..._TIMEOUT` | Export timeout, milliseconds |
| `..._COMPRESSION` | `none` or `gzip`; signal value wins over the common one |
| `OTEL_{TRACES,METRICS,LOGS}_EXPORTER` | `none` turns that signal off; when set, the list must contain `otlp` to export |
| `OTEL_METRIC_EXPORT_INTERVAL`, `OTEL_METRIC_EXPORT_TIMEOUT` | Metric reader timing, milliseconds |
| `OTEL_BLRP_MAX_QUEUE_SIZE`, `OTEL_BLRP_MAX_EXPORT_BATCH_SIZE`, `OTEL_BLRP_SCHEDULE_DELAY`, `OTEL_BLRP_EXPORT_TIMEOUT` | Log batch queue, batch size and timing |
| `OTEL_SDK_DISABLED` | `true` makes every OpenTelemetry provider in the service collection a no-op |

An enabled endpoint that is not an absolute `http` or `https` URI fails startup with `InvalidOpenTelemetryEndpoint`. Trace-only export: set only `OTEL_EXPORTER_OTLP_TRACES_ENDPOINT`, because the common endpoint enables all signals. Only OTLP exporters are installed.

## Sampling and propagation

- `OTEL_TRACES_SAMPLER`: `always_on`, `always_off`, `traceidratio`, or the `parentbased_` form of each; default `parentbased_always_on`. It wins over a sampler set in `ConfigureTracing`.
- `OTEL_TRACES_SAMPLER_ARG`: required for the ratio samplers, an invariant-culture number from 0 to 1 (such as `0`, `0.25` or `1`, with `.` as the decimal separator); anything else fails startup with `InvalidOpenTelemetrySamplerArgument`. There is no fallback ratio.
- A parent-based sampler follows the caller's decision, so an unsampled upstream hides the whole downstream trace. Justify a ratio with a measured span rate.
- `OTEL_PROPAGATORS`: `tracecontext,baggage` by default, or `none`; other names are not installed. It controls what ASP.NET Core extracts from incoming requests. `none` does not stop the default `HttpClient` header injection, so outgoing calls, including the Chronicle client's gRPC calls, still carry trace context.

## Metric views and policies

Off by default: the SDK keeps its buckets, its 2000-series limit and any `AddView` the host registered. With `EnableMetricViews = true`, Cratis owns one composed view per matching instrument. Boundary precedence: policy, instrument advice, Cratis seconds buckets, SDK default. Arc's duration histograms carry their own advice, so change their buckets with a policy.

```csharp
builder.AddCratisOpenTelemetry(options =>
{
    options.EnableMetricViews = true;
    options.MetricPolicies["cratis.arc.read_protection.events"] = new() { TagKeys = ["command", "category", "model"] };
    options.MetricPolicies["cratis.arc.command.duration"] = new() { Boundaries = [0.01, 0.05, 0.1, 0.25, 0.5, 1, 2.5], CardinalityLimit = 500 };
});
```

- Limits must be positive, boundaries finite and strictly ascending, tag keys non-blank; otherwise registration throws `InvalidMetricPolicy`, whether or not views are enabled.
- Another `AddView` matching the same instrument creates a second stream; move it into `MetricPolicies` before opting in.
- Opting in changes `le` bucket labels and `TagKeys` merges series: update dashboards, and alert on the `otel.metric.overflow=true` point instead of hiding it.

## Exception logs

By default, exception logs keep `exception.type` and drop the message and stack trace. `IncludeExceptionDetails = true` exports both; keep it off where logs leave the machine. Templates, structured values and scopes are exported as written, so redact before logging.
