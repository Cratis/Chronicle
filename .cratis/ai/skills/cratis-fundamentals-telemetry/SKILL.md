---
name: cratis-fundamentals-telemetry
description: Use when declaring generated Cratis .NET metrics and spans, or diagnosing missing exports. Not for reviewing service-wide observability and alerting (use cratis-observability).
license: MIT
---
<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/SKILL.md -->

<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Generated metrics and traces

Use this when a service needs measurements and spans, not business facts. Keep event sourcing and audit records separate from telemetry.

## 1. Declare instrumentation beside its owner

Reference `Cratis.Fundamentals` for runtime types and `Cratis.Observability.SourceGenerators` for generation. Use a **static partial class in a namespace**, containing **static partial methods**. A partial instance class is not enough. Prefer extension declarations with short, unqualified attribute/type names, as below.

This declaration file is complete; it assumes the application's existing `ReportWorker` class in `MyApplication.Reports`:

```csharp
// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Metrics;
using Cratis.Traces;

namespace MyApplication.Reports;

public static partial class ReportInstrumentation
{
    [Counter<int>("reports.completed", "Completed reports")]
    internal static partial void Completed(this IMeter<ReportWorker> meter,
        string outcome);

    [Gauge<int>("reports.pending", "Pending reports")]
    internal static partial void Pending(this IMeter<ReportWorker> meter, int count);

    [Histogram<double>("reports.duration", "Report duration", "s")]
    internal static partial void Duration(this IMeter<ReportWorker> meter, double seconds);

    [Span("reports.build")]
    internal static partial IActivityScope<ReportWorker> Build(
        this IActivitySource<ReportWorker> source,
        string format);
}
```

- The first metric argument is `IMeter<T>` or `IMeterScope<T>`. A counter without a measurement increments by one. The first remaining parameter, in any position, whose type exactly matches the attribute's numeric type is the measurement, not a tag; avoid a second parameter of that type. Gauges and histograms require that measurement.
- Remaining parameters are tags. Metric keys default to parameter names; span keys default to snake_case. `[Tag("key")]` from `Cratis.Diagnostics` overrides either.
- `IMeterScope<T>` merges scope tags with method tags. Do not put credentials, personal payloads or unbounded entity IDs in metric labels; choose bounded categories.
- Name, description and optional UCUM unit are distinct. A duration in seconds uses `"s"` and a measurement in seconds, not milliseconds.
- A span returns `IActivityScope<T>` and takes `IActivitySource<T>` first. Assign the returned scope with `using`; `CRT0001` checks disposal.

Call-site excerpt inside the existing worker, with injected `IMeter<ReportWorker> meter` and `IActivitySource<ReportWorker> source`:

```csharp
using var activity = source.Build("pdf");
meter.Pending(3);
meter.Completed("succeeded");
meter.Duration(0.25);
```

This shows recording, not report execution. Both `AddBindingsByConvention()` and `AddSelfBindings()` register unkeyed `IMeter<>` and `IActivitySource<>` as singletons. For a plain host, use the normal type-discovery/convention setup from `cratis-fundamentals-type-discovery` (in `cratis/fundamentals/type-discovery`); a generated method alone does not register its dependencies.

## 2. Subscribe the actual instrumentation name

**Unkeyed instruments use `typeof(T).FullName`**, not the metric name and not the host service name. `AddCratisInstrumentation()` subscribes only to `Cratis.*`. An application namespace such as `MyApplication.Reports.ReportWorker` needs an explicit meter/source subscription. This is the first check when generation works but nothing is exported.

Reference `Cratis.OpenTelemetry` explicitly for SDK/exporter setup. Host-setup excerpt for an existing `IHostApplicationBuilder builder` (including a `WebApplicationBuilder`), before building the host:

```csharp
using Cratis.OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using MyApplication.Reports;

builder.AddCratisOpenTelemetry(options =>
{
    options.ConfigureMetrics = metrics => metrics.AddMeter(typeof(ReportWorker).FullName!);
    options.ConfigureTracing = tracing => tracing.AddSource(typeof(ReportWorker).FullName!);
});
```

`AddCratisOpenTelemetry` extends `IHostApplicationBuilder`. **Choose `WithCratis` when** the host already owns OpenTelemetry setup: use `services.AddOpenTelemetry().WithCratis(configuration, configure)` instead; `WithCratis` extends `OpenTelemetryBuilder`. Do not add both setups. If the application only wants subscription helpers, `AddCratisInstrumentation()` extends both `TracerProviderBuilder` and `MeterProviderBuilder`, not the service collection.

Shared setup adds Cratis sources/meters, ASP.NET Core and HTTP client instrumentation, runtime metrics, and scoped/formatted logs. Application callbacks run before DI is built.

## 3. Configure export, without baking endpoints or secrets into code

Run with a local listener by default. **Choose OTLP export when** a collector should receive the signals; use [OTLP configuration](references/otlp-export.md) to set the endpoint and verify the selected signals.

## Verify the emitted signals

- For Prometheus, descriptions are HELP text, not units. If rebuilding changes a published name, compare the actual export with dashboards and alerts before changing consumers.
- When changing a generated instrument, check consumers of the published name before renaming it. For the rename procedure, see `cratis-observability` (in `cratis/application`).
- Build with analyzers and warnings as errors. Inspect generated implementations for correct measurements/tags and scope disposal. Do not edit generated files.
- Exercise one code path with a listener or the configured collector: observe the counter increment, histogram unit/measurement and completed span. A build is not proof of export. Check namespace subscriptions, SDK disablement, sampler and endpoint independently before diagnosing the collector.
