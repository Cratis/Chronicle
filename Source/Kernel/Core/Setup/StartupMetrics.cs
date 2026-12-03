// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Sys;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Orleans.Hosting;

/// <summary>
/// Holds the silo's startup measurements for collection throughout the lifetime of the process.
/// </summary>
internal sealed class StartupMetrics
{
    const double NotRecorded = -1;

    static readonly string[] _phaseNames = Enum.GetNames<Phase>();

    readonly double[] _phaseDurations = Enumerable.Repeat(NotRecorded, _phaseNames.Length).ToArray();
    double _duration = NotRecorded;
    BackgroundResult? _background;

    /// <summary>
    /// Initializes a new instance of the <see cref="StartupMetrics"/> class.
    /// </summary>
    /// <param name="meter">The silo's Chronicle meter.</param>
    public StartupMetrics([FromKeyedServices(WellKnown.MeterName)] IMeter<StartupMetrics> meter)
    {
        meter.ActualMeter?.CreateObservableGauge(
            WellKnownMetricNames.StartupPhaseDuration,
            ObservePhases,
            WellKnownMetricNames.StartupPhaseDurationUnit,
            "Duration of a completed startup phase");
        meter.ActualMeter?.CreateObservableGauge<double>(
            WellKnownMetricNames.StartupDuration,
            ObserveDuration,
            WellKnownMetricNames.StartupDurationUnit,
            "Duration of the startup task, excluding background work");
        meter.ActualMeter?.CreateObservableGauge(
            WellKnownMetricNames.StartupCompleted,
            () => Volatile.Read(ref _duration) == NotRecorded ? 0 : 1,
            WellKnownMetricNames.StartupCompletedUnit,
            "Whether the startup task has completed");
        meter.ActualMeter?.CreateObservableGauge<double>(
            WellKnownMetricNames.StartupBackgroundDuration,
            ObserveBackgroundDuration,
            WellKnownMetricNames.StartupBackgroundDurationUnit,
            "Duration of background startup work once it finishes");
        meter.ActualMeter?.CreateObservableGauge(
            WellKnownMetricNames.StartupBackgroundUnits,
            ObserveBackgroundUnits,
            WellKnownMetricNames.StartupBackgroundUnitsUnit,
            "Completed and failed units when background startup work finishes");

        var informationalVersion = KernelVersion.InformationalVersion;
        var build = new Measurement<int>(
            1,
            new KeyValuePair<string, object?>[]
            {
                new(WellKnownTelemetryAttributes.BuildVersion, KernelVersion.ParseVersion(informationalVersion)),
                new(WellKnownTelemetryAttributes.BuildCommit, KernelVersion.ParseCommitSha(informationalVersion))
            });
        meter.ActualMeter?.CreateObservableGauge(
            WellKnownMetricNames.BuildInfo,
            () => build,
            WellKnownMetricNames.BuildInfoUnit,
            "Version and commit of the running kernel");
    }

    /// <summary>The timed startup phases.</summary>
    internal enum Phase
    {
        /// <summary>Cluster and storage admission.</summary>
        Admission = 0,

        /// <summary>System event store setup.</summary>
        SystemEventStore = 1,

        /// <summary>Application event store setup.</summary>
        EventStores = 2,

        /// <summary>Recovery of persisted jobs.</summary>
        JobRecovery = 3,

        /// <summary>Authentication setup.</summary>
        Authentication = 4
    }

    /// <summary>Gets the name used in logs and metrics for a phase.</summary>
    /// <param name="phase">The startup phase.</param>
    /// <returns>The phase name.</returns>
    internal static string GetPhaseName(Phase phase) => _phaseNames[(int)phase];

    /// <summary>Records a phase duration the first time the phase completes.</summary>
    /// <param name="phase">The completed phase.</param>
    /// <param name="duration">The elapsed time.</param>
    internal void RecordPhase(Phase phase, TimeSpan duration) =>
        Interlocked.CompareExchange(ref _phaseDurations[(int)phase], duration.TotalSeconds, NotRecorded);

    /// <summary>Records the duration the first time the startup task completes.</summary>
    /// <param name="duration">The elapsed time.</param>
    internal void RecordCompletion(TimeSpan duration) =>
        Interlocked.CompareExchange(ref _duration, duration.TotalSeconds, NotRecorded);

    /// <summary>Records the first terminal background result, excluding stop and abort.</summary>
    /// <param name="duration">The elapsed time, including retry delays.</param>
    /// <param name="completed">The number of successfully rehydrated namespaces.</param>
    /// <param name="failed">The number of namespaces or unlisted stores still failing.</param>
    internal void RecordBackgroundCompletion(TimeSpan duration, int completed, int failed) =>
        LazyInitializer.EnsureInitialized(ref _background, () => new BackgroundResult(duration.TotalSeconds, completed, failed));

    IEnumerable<Measurement<double>> ObservePhases()
    {
        for (var index = 0; index < _phaseNames.Length; index++)
        {
            var duration = Volatile.Read(ref _phaseDurations[index]);
            if (duration != NotRecorded)
            {
                yield return new Measurement<double>(duration, new KeyValuePair<string, object?>(WellKnownTelemetryAttributes.StartupPhase, _phaseNames[index]));
            }
        }
    }

    IEnumerable<Measurement<double>> ObserveDuration()
    {
        var duration = Volatile.Read(ref _duration);
        return duration == NotRecorded ? [] : [new(duration)];
    }

    IEnumerable<Measurement<double>> ObserveBackgroundDuration() =>
        Volatile.Read(ref _background) is { } result ? [new(result.Duration)] : [];

    IEnumerable<Measurement<int>> ObserveBackgroundUnits()
    {
        if (Volatile.Read(ref _background) is not { } result) yield break;

        yield return new(result.Completed, new KeyValuePair<string, object?>(WellKnownTelemetryAttributes.StartupBackgroundOutcome, "completed"));
        yield return new(result.Failed, new KeyValuePair<string, object?>(WellKnownTelemetryAttributes.StartupBackgroundOutcome, "failed"));
    }

    sealed record BackgroundResult(double Duration, int Completed, int Failed);
}
