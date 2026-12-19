<!-- cratis-ai-managed: skills/cratis-fundamentals-telemetry/references/csharp.md -->
<!-- Copyright (c) Cratis. All rights reserved. -->
<!-- Licensed under the MIT license. See LICENSE file in the project root for full license information. -->

# Typed metrics and spans in C#

## Contents

- Packages
- Declaring instruments
- Recording
- Runtime types
- Registration
- Host telemetry setup
- Build-time diagnostics
- Configuration
- Verify in a listener
- Pitfalls

## Packages

- `Cratis.Fundamentals`: the instrument attributes, typed meters and activity sources, scopes and registration.
- `Cratis.Observability.SourceGenerators`: the generator and the span-disposal analyzer. Reference it directly in every project that declares instruments. Analyzers do not flow through another package's dependency, so referencing Arc or Chronicle is not enough. `Cratis.Metrics.Roslyn` is a forwarding name for the same generator; replace it with this package.
- `Cratis.OpenTelemetry`: the host telemetry setup and OTLP export. Reference it only in the host project.

## Declaring instruments

One container per owner, in its own file beside the owner. `ReportWorker` is the owner class in the same namespace:

```csharp
using Cratis.Diagnostics;
using Cratis.Metrics;
using Cratis.Traces;

namespace Contoso.Reporting;

public static partial class ReportWorkerInstrumentation
{
    [Counter<int>("contoso.reporting.report.completed", "Reports finished, by outcome")]
    internal static partial void ReportCompleted(this IMeter<ReportWorker> meter, string outcome);

    [Gauge<int>("contoso.reporting.queue.pending", "Reports waiting to be built")]
    internal static partial void PendingReports(this IMeter<ReportWorker> meter, int count);

    [Histogram<double>("contoso.reporting.report.duration", "Time to build one report", "s")]
    internal static partial void ReportDuration(
        this IMeter<ReportWorker> meter,
        double seconds,
        [Tag("contoso.reporting.report.format")] string format);

    [Span("contoso.reporting.report.build")]
    internal static partial IActivityScope<ReportWorker> BuildReport(
        this IActivitySource<ReportWorker> source,
        [Tag("contoso.reporting.report.format")] string format);
}
```

- **Container**: a `static partial class` declared directly in a block or file-scoped namespace, not nested and not in the global namespace. Methods are `static partial` with an access modifier and no body.
- **`[Counter<T>(name, description)]`**, **`[Gauge<T>(…)]`**, **`[Histogram<T>(…)]`**: an optional third argument is the unit (`"s"`, `"By"`, `"{report}"`). `T` is a numeric type that .NET instruments accept, such as `int`, `long` or `double`.
- **`[Span(name)]`**: an optional second argument is an `ActivityKind` (`Server`, `Client`, `Producer`, `Consumer`).
- **First parameter**: `this IMeter<TOwner>` or `this IMeterScope<TOwner>` for metrics, `this IActivitySource<TOwner>` for spans. A span returns `IActivityScope<TOwner>` for the same owner.
- **Measurement**: the first later parameter whose type is written as the C# keyword for `T`: `byte`, `short`, `int`, `long`, `float`, `double` or `decimal`. Write the keyword even when the attribute spells `T` as `Int32` or `System.Double`. A parameter written `Int32`, `System.Int32` or `int?` is a tag instead, and a counter then adds one per call. `[Tag]` cannot change the selection: on the measurement it is ignored, and a later parameter of the same type is always a tag.
- **`[Tag("key")]`** (`Cratis.Diagnostics`) on any tag parameter: emits that key verbatim. Without it, a metric key is the parameter name and a span key is its snake_case form.

## Recording

`IReportRenderer` is an illustrative application service:

```csharp
using System.Diagnostics;
using Cratis.Metrics;
using Cratis.Traces;

namespace Contoso.Reporting;

public class ReportWorker(IMeter<ReportWorker> meter, IActivitySource<ReportWorker> source, IReportRenderer renderer)
{
    public async Task Build(string format)
    {
        using var span = source.BuildReport(format);
        var started = Stopwatch.GetTimestamp();
        try
        {
            await renderer.Render(format);
            meter.ReportCompleted("succeeded");
        }
        catch (Exception exception)
        {
            span.Activity?.SetStatus(ActivityStatusCode.Error);
            span.Activity?.SetTag("error.type", exception.GetType().FullName);
            meter.ReportCompleted("failed");
            throw;
        }
        finally
        {
            meter.ReportDuration(Stopwatch.GetElapsedTime(started).TotalSeconds, format);
        }
    }
}
```

- Hold every span scope with `using var` (or a `using` block). The scope's `Activity` is `null` when nothing listens, so always use `?.`. When the sampler drops the span, `Activity` can still be non-null with `IsAllDataRequested` and `Recorded` false; it is never exported, so guard costly tag work with `span.Activity?.IsAllDataRequested == true`.
- Shared tags: declare the metric method with `this IMeterScope<ReportWorker> scope` and call it on `meter.BeginScope(new { region = "eu-west" })`. The scope's tags are added after the method's tags, so do not repeat a method tag key in the scope.

## Runtime types

| Type | Namespace | Use |
| --- | --- | --- |
| `IMeter<TOwner>` | `Cratis.Metrics` | Inject; `ActualMeter` is the platform `Meter` |
| `IMeterScope<TOwner>` | `Cratis.Metrics` | From `meter.BeginScope(IDictionary<string, object>)`, or `meter.BeginScope(object)`, which uses public instance property names as keys and skips null values. The object form reads properties by reflection, so preserve the type when trimming |
| `IActivitySource<TOwner>` | `Cratis.Traces` | Inject; `ActualSource` is the platform `ActivitySource` |
| `IActivityScope<TOwner>` | `Cratis.Traces` | Returned by a span method; `Activity` for status, tags and events; `Dispose()` stops the span |
| `Meter<TOwner>`, `ActivitySource<TOwner>` | `Cratis.Metrics`, `Cratis.Traces` | Construct over a supplied platform `Meter` or `ActivitySource` (specs, deliberate sharing); the parameterless constructor names the scope after the owner |

An owner's scope name is `typeof(TOwner).FullName`, or the short `Name` when there is no full name (a type built from open generic parameters). A closed generic owner's full name embeds assembly-qualified type arguments, so give a generic owner a named scope.

An instrument the generator does not declare (an up-down counter, or an observable instrument read by callback) is created on `ActualMeter`. Create it once, in a singleton, because every create call adds another instrument to the meter.

## Registration

- **With Arc**: Arc's host setup registers `IMeter<>` and `IActivitySource<>` for every owner.
- **Without Arc**: `services.AddBindingsByConvention()` or `services.AddSelfBindings()` registers both (see `cratis-fundamentals-type-discovery`). A host that uses neither registers the open generics itself as singletons: `IMeter<>` to `UnkeyedMeter<>` and `IActivitySource<>` to `UnkeyedActivitySource<>`.
- **Named scope**:

  ```csharp
  services.AddNamedMeter("Contoso.Reporting", "1.4.0");
  services.AddNamedActivitySource("Contoso.Reporting", "1.4.0");
  ```

  A consumer takes `[FromKeyedServices("Contoso.Reporting")] IMeter<ReportWorker> meter` (and the same for `IActivitySource<ReportWorker>`). Subscribe `"Contoso.Reporting"`, not the owner's type name. The version argument is optional. The shared platform `System.Diagnostics.Metrics.Meter` and `System.Diagnostics.ActivitySource` resolve by the same key, for instruments the generator cannot declare.

## Host telemetry setup

One-call setup on an `IHostApplicationBuilder` (including `WebApplicationBuilder`), subscribing the owner's scope:

```csharp
using Cratis.OpenTelemetry;
using Contoso.Reporting;

builder.AddCratisOpenTelemetry(options =>
{
    options.ConfigureMetrics = metrics => metrics.AddMeter(typeof(ReportWorker).FullName!);
    options.ConfigureTracing = tracing => tracing.AddSource(typeof(ReportWorker).FullName!);
});
```

| Capability | API |
| --- | --- |
| Compose into an existing builder | `services.AddOpenTelemetry().WithCratis(options => …)` reads `IConfiguration` from the service provider; `WithCratis(configuration, options => …)` takes telemetry settings directly |
| Cratis-only subscription | `tracing.AddCratisInstrumentation()` and `metrics.AddCratisInstrumentation()` on the provider builders (`InstrumentationExtensions.InstrumentationScope` is `"Cratis.*"`) |
| Trace and metric callbacks | `ConfigureTracing` (`Action<TracerProviderBuilder>`), `ConfigureMetrics` (`Action<MeterProviderBuilder>`) |
| Replace the health-path filter | In `ConfigureTracing`: `tracing.AddAspNetCoreInstrumentation(o => o.Filter = context => !context.Request.Path.StartsWithSegments("/probes"))` |
| Service name and version | `ServiceName`, `ServiceVersion`: fallbacks only. A name, version or detector the host configures on the resource before the Cratis setup is kept |
| Exception details | `IncludeExceptionDetails`. While `false`, exported logs lose the `exception.message` and `exception.stacktrace` attributes, and a log with an exception loses its `Exception` and `FormattedMessage` but keeps `exception.type` (the full type name). The message template, other state values and scopes export as logged, so redact before logging |
| Metric views | `EnableMetricViews` |
| Cardinality limit | `MetricCardinalityLimit` (`CratisOpenTelemetryOptions.DefaultMetricCardinalityLimit`) |
| Seconds histogram boundaries | `SecondsHistogramBoundaries`; `null` clears them |
| Metric policy | `MetricPolicies[instrumentName] = new() { TagKeys = …, Boundaries = …, CardinalityLimit = … }` |

Shaping one application histogram (policies apply only while views are on):

```csharp
builder.AddCratisOpenTelemetry(options =>
{
    options.EnableMetricViews = true;
    options.MetricPolicies["contoso.reporting.report.duration"] = new()
    {
        TagKeys = ["contoso.reporting.report.format"],
        Boundaries = [0.5, 1, 2.5, 5, 10, 30]
    };
});
```

Startup failures name their cause: `InvalidMetricPolicy` (a limit, boundary list or tag key), `InvalidOpenTelemetryEndpoint` (the offending key) and `InvalidOpenTelemetrySamplerArgument`.

## Build-time diagnostics

| Id | Severity | Meaning |
| --- | --- | --- |
| `CRT0001` | Warning | An `IActivityScope<T>` is discarded or assigned without `using` |
| `METRICS001` | Error | A metric method has no parameters |
| `METRICS002` | Error | A metric method's first parameter is not `IMeter<>` or `IMeterScope<>` |
| `METRICS0013` | Error | A gauge or histogram has no measurement parameter |
| `TRACES001` | Error | A span method has no parameters |
| `TRACES002` | Error | A span method's first parameter is not `IActivitySource<>` |
| `TRACES003` | Error | A span method does not return `IActivityScope<>` |

## Configuration

Read [OTLP export in C#](csharp-otlp-export.md) for the `OTEL_*` keys the host setup reads, how export is enabled, what `OTEL_PROPAGATORS` does and does not stop, and the order to check when a signal is missing.

## Verify in a listener

Wrap a private platform meter so the spec sees only its own instruments:

```csharp
using System.Diagnostics.Metrics;
using Contoso.Reporting;
using Cratis.Metrics;

using var platformMeter = new Meter("Specs.Reporting");
var meter = new Meter<ReportWorker>(platformMeter);
var completed = 0;
using var listener = new MeterListener
{
    InstrumentPublished = (instrument, meterListener) =>
    {
        if (instrument.Meter == platformMeter) meterListener.EnableMeasurementEvents(instrument);
    }
};
listener.SetMeasurementEventCallback<int>((_, value, _, _) => completed += value);
listener.Start();

meter.ReportCompleted("succeeded");
```

`completed` is now 1. The declarations are `internal`, so the spec project needs access to the declaring project's internals. For spans, register an `ActivityListener` whose `ShouldListenTo` matches the source name, whose `Sample` returns `ActivitySamplingResult.AllDataAndRecorded`, and whose `ActivityStopped` collects the activities. To read generated code, look under the analyzer `Cratis.Metrics.Roslyn` in the IDE's generated sources.

## Pitfalls

- **Qualified or aliased names.** The generator recognises `[Counter<…>]`, `[Gauge<…>]`, `[Histogram<…>]`, `[Span(…)]`, `IMeter<…>`, `IMeterScope<…>`, `IActivitySource<…>` and `IActivityScope<…>` by how they are written. Import `Cratis.Metrics` and `Cratis.Traces` and use the short names.
- **Missing access modifier.** A `static partial void` method without one compiles even when nothing generates its body, and the compiler then removes every call. With `internal` or `public`, a missing body is a build error.
- **Duplicate names.** The generated file is named after the container class, and each metric method gets a generated field named after it. Keep one container's declarations in one file, give the class a name unique in the project, and do not overload metric method names.
- **Wrong container shape.** A class that is not `static partial` is skipped, so its methods have no bodies. A nested class or a class in the global namespace makes the generator fail for the whole project (warning `CS8785`), so every container loses its bodies.
- **Generator not referenced.** Every declared method then lacks a body and the build fails on each one. Add `Cratis.Observability.SourceGenerators` to that project.
