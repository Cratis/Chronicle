// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;

namespace Cratis.Chronicle.Observation;

/// <summary>
/// Records successful observer snapshots by the local operation that triggered the save.
/// </summary>
internal static class ObserverStateWriteMetrics
{
    static readonly Lazy<Counter<long>> _writes = new(() => new Meter(WellKnown.MeterName).CreateCounter<long>(
        WellKnownMetricNames.ObserverStateWrites,
        WellKnownMetricNames.ObserverStateWritesUnit,
        "Number of successful observer state snapshot saves"));
    static readonly AsyncLocal<ObserverStateWriteCause> _cause = new();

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
    internal static void RecordSave()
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
            _writes.Value.Add(1, new KeyValuePair<string, object?>("cause", cause));
        }
        catch (Exception ex) when (ObservationOnlyFailures.CanBeContained(ex))
        {
            // A telemetry failure must not turn a successful save into a failed write.
        }
    }
}
