// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Serialization;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Configuration;

/// <summary>
/// Represents the telemetry configuration.
/// </summary>
public class Telemetry
{
    /// <summary>
    /// The default for <see cref="MetricSeriesLimit"/>.
    /// </summary>
    public const int DefaultMetricSeriesLimit = 500;

    const int DefaultMongoDBMetricSeriesLimit = 1000;

    EventSourceIdTracing? _eventSourceIdTracing;
    int? _metricSeriesLimit;

    /// <summary>
    /// Gets or inits the metric naming mode. Legacy is the default until the next major release;
    /// Convention opts into the shared names, and Both publishes both sets during migration.
    /// </summary>
    public MetricNames MetricNames { get; init; } = MetricNames.Legacy;

    /// <summary>
    /// Gets or inits whether Orleans runtime and grain-call spans are exported. Defaults to false:
    /// these sources accounted for about 99% of kernel spans. Trace context propagation stays enabled.
    /// </summary>
    public bool OrleansTracing { get; init; }

    /// <summary>
    /// Gets or inits how event source ids are included in spans. The default is Hashed. When no
    /// <see cref="EventSourceIdHashKey"/> is configured, a random key is generated for the lifetime of the process,
    /// so hashes only correlate within one process.
    /// </summary>
    public EventSourceIdTracing EventSourceIdTracing
    {
        get => _eventSourceIdTracing ?? EventSourceIdTracing.Hashed;
        init => _eventSourceIdTracing = value;
    }

    /// <summary>
    /// Gets or inits the deployment key used to hash event source ids. The key is never emitted in telemetry.
    /// </summary>
    [JsonIgnore]
    public string? EventSourceIdHashKey { get; init; }

    /// <summary>
    /// Gets whether gRPC client tracing is enabled. Defaults to false.
    /// </summary>
    /// <remarks>
    /// Client spans for every kernel-to-kernel or outbound gRPC call account for a large share
    /// of trace volume, so this instrumentation is opt-in.
    /// </remarks>
    public bool GrpcClientTracing { get; init; }

    /// <summary>
    /// Gets or inits whether Chronicle records MongoDB command and connection pool metrics. Defaults to false.
    /// </summary>
    public bool MongoDBCommandMetrics { get; init; }

    /// <summary>
    /// Gets or inits the minimum MongoDB command duration or in-flight age to log. Defaults to one second.
    /// </summary>
    /// <remarks>
    /// Zero or below disables slow-command logging. This option requires <see cref="MongoDBCommandMetrics"/>.
    /// </remarks>
    public TimeSpan MongoDBSlowCommandThreshold { get; init; } = TimeSpan.FromSeconds(1);

    /// <summary>
    /// Gets or inits the throttle window per MongoDB command and collection class and the period of the in-flight report.
    /// Defaults to one minute. Values below one second use the default.
    /// </summary>
    public TimeSpan MongoDBSlowCommandLogInterval { get; init; } = TimeSpan.FromMinutes(1);

    /// <summary>
    /// Gets or inits the most series each metric instrument holds. Defaults to 500, or 1000 with MongoDB command metrics enabled.
    /// </summary>
    /// <remarks>
    /// The SDK pre-allocates this many points per instrument, so raising it costs memory for every instrument. Beyond the
    /// limit, measurements fold into one overflow series that carries only the attribute otel.metric.overflow=true. A
    /// value below 1 uses the default.
    /// </remarks>
    public int MetricSeriesLimit
    {
        get => _metricSeriesLimit ?? ConfiguredDefaultMetricSeriesLimit;
        init => _metricSeriesLimit = value;
    }

    /// <summary>
    /// Gets the slow-command logging interval, or one minute when configured below one second.
    /// </summary>
    internal TimeSpan EffectiveMongoDBSlowCommandLogInterval =>
        MongoDBSlowCommandLogInterval < TimeSpan.FromSeconds(1) ? TimeSpan.FromMinutes(1) : MongoDBSlowCommandLogInterval;

    /// <summary>
    /// Gets the series limit to apply: <see cref="MetricSeriesLimit"/>, or the default when it is below 1.
    /// </summary>
    internal int EffectiveMetricSeriesLimit => MetricSeriesLimit < 1 ? ConfiguredDefaultMetricSeriesLimit : MetricSeriesLimit;

    /// <summary>
    /// Gets whether a hash key must be valid: hashing was chosen explicitly, or a key was supplied.
    /// The implicit default of hashing without any key uses a generated key and needs none.
    /// </summary>
    internal bool RequiresHashKey =>
        EventSourceIdTracing == EventSourceIdTracing.Hashed &&
        (_eventSourceIdTracing.HasValue || !string.IsNullOrEmpty(EventSourceIdHashKey));

    int ConfiguredDefaultMetricSeriesLimit => MongoDBCommandMetrics ? DefaultMongoDBMetricSeriesLimit : DefaultMetricSeriesLimit;
}
