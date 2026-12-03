// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Records successful observer snapshots by the local operation that triggered the save.
/// </summary>
/// <param name="metrics">The metric set for observer snapshot saves.</param>
internal sealed class ObserverStateWriteMetrics(MetricSet metrics)
{
    static readonly AsyncLocal<ObserverStateWriteCause> _cause = new();
    readonly Lazy<MetricInstrument<long, CounterMetricRecorder<long>>> _writes = new(() => metrics.Counter<long>(
        WellKnownMetricNames.ObserverStateWrites,
        WellKnownMetricNames.ObserverStateWritesUnit,
        "Number of successful observer state snapshot saves",
        WellKnownTelemetryAttributes.ObserverStateWriteCause));

    /// <summary>
    /// Carries the cause through Orleans' in-process storage call without exporting it to other grain calls.
    /// </summary>
    /// <param name="cause">The trigger for this save.</param>
    /// <param name="write">The snapshot write.</param>
    /// <returns>The snapshot write task.</returns>
    internal static async Task Write(ObserverStateWriteCause cause, Func<Task> write)
    {
        var previous = _cause.Value;
        _cause.Value = cause;
        try
        {
            await write();
        }
        finally
        {
            _cause.Value = previous;
        }
    }

    /// <summary>
    /// Records a successful snapshot save in the current async scope.
    /// </summary>
    internal void RecordSave()
    {
        var cause = _cause.Value switch
        {
            ObserverStateWriteCause.DebouncedProgress => "debounced_progress",
            ObserverStateWriteCause.InFlightMarker => "in_flight_marker",
            ObserverStateWriteCause.AfterHandling => "after_handling",
            _ => "other"
        };
        try
        {
            _writes.Value.Record(1, cause);
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // A telemetry failure must not turn a successful save into a failed write.
        }
    }
}
