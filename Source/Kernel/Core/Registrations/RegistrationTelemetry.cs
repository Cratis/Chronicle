// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Registrations.Telemetry;
using Cratis.DependencyInjection;
using Cratis.Metrics;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Registrations;

/// <summary>Publishes registration measurements with bounded, convention-only tags.</summary>
[Singleton]
public sealed class RegistrationTelemetry : IRegistrationTelemetry
{
    static readonly FrozenDictionary<RegistrationKind, string> _kindValues = new Dictionary<RegistrationKind, string>
    {
        [RegistrationKind.EventTypes] = "event_types",
        [RegistrationKind.Constraints] = "constraints",
        [RegistrationKind.ReadModels] = "read_models",
        [RegistrationKind.Projections] = "projections",
        [RegistrationKind.Reactors] = "reactors",
        [RegistrationKind.Reducers] = "reducers",
    }.ToFrozenDictionary();

    static readonly FrozenDictionary<KernelRegistrationOutcome, string> _outcomeValues = new Dictionary<KernelRegistrationOutcome, string>
    {
        [KernelRegistrationOutcome.Applied] = "applied",
        [KernelRegistrationOutcome.Unchanged] = "unchanged",
        [KernelRegistrationOutcome.Refused] = "refused",
        [KernelRegistrationOutcome.Failed] = "failed",
        [KernelRegistrationOutcome.AcceptedPending] = "accepted_pending",
        [KernelRegistrationOutcome.Joined] = "joined",
        [KernelRegistrationOutcome.Cancelled] = "cancelled",
        [KernelRegistrationOutcome.Ignored] = "ignored",
    }.ToFrozenDictionary();

    readonly MetricInstrument<long, CounterMetricRecorder<long>> _received;
    readonly MetricInstrument<long, CounterMetricRecorder<long>> _definitions;
    readonly MetricInstrument<long, CounterMetricRecorder<long>> _outcomes;
    readonly MetricInstrument<long, CounterMetricRecorder<long>> _deferredCompletions;
    readonly HistogramMetricRecorder<double> _duration;
    readonly HistogramMetricRecorder<double>[] _phases;

    /// <summary>Initializes the registration instruments on the shared Chronicle meter.</summary>
    /// <param name="meter">The shared meter.</param>
    public RegistrationTelemetry([FromKeyedServices(WellKnown.MeterName)] IMeter<RegistrationTelemetry> meter)
        : this(meter.ActualMeter)
    {
    }

    /// <summary>Initializes the recorder with an optional meter.</summary>
    /// <param name="meter">The meter, or null to disable recording.</param>
    internal RegistrationTelemetry(Meter? meter)
    {
        var metrics = new MetricSet(meter, MetricNames.Convention);
        _received = metrics.ConventionOnlyCounter<long>(WellKnownMetricNames.RegistrationReceived, WellKnownMetricNames.RegistrationReceivedUnit, "Registration requests received", WellKnownTelemetryAttributes.RegistrationKind);
        _definitions = metrics.ConventionOnlyCounter<long>(WellKnownMetricNames.RegistrationDefinitionsReceived, WellKnownMetricNames.RegistrationDefinitionsReceivedUnit, "Definitions in received registration requests", WellKnownTelemetryAttributes.RegistrationKind);
        _outcomes = metrics.ConventionOnlyCounter<long>(WellKnownMetricNames.RegistrationOutcomes, WellKnownMetricNames.RegistrationOutcomesUnit, "Kernel answers to registration requests", WellKnownTelemetryAttributes.RegistrationKind, WellKnownTelemetryAttributes.RegistrationOutcome);
        _deferredCompletions = metrics.ConventionOnlyCounter<long>(WellKnownMetricNames.RegistrationDeferredCompletions, WellKnownMetricNames.RegistrationDeferredCompletionsUnit, "Terminal outcomes persisted for deferred registrations", WellKnownTelemetryAttributes.RegistrationKind, WellKnownTelemetryAttributes.RegistrationOutcome);
        _duration = Histogram(metrics, WellKnownMetricNames.RegistrationDuration, WellKnownMetricNames.RegistrationDurationUnit, "Time to answer a registration request");
        _phases =
        [
            Histogram(metrics, WellKnownMetricNames.RegistrationDetectingDuration, WellKnownMetricNames.RegistrationDetectingDurationUnit, "Time spent detecting registration changes"),
            Histogram(metrics, WellKnownMetricNames.RegistrationEngineDuration, WellKnownMetricNames.RegistrationEngineDurationUnit, "Time spent registering with the projection engine"),
            Histogram(metrics, WellKnownMetricNames.RegistrationSubscribingDuration, WellKnownMetricNames.RegistrationSubscribingDurationUnit, "Time spent establishing observer subscriptions"),
            Histogram(metrics, WellKnownMetricNames.RegistrationRetiringDuration, WellKnownMetricNames.RegistrationRetiringDurationUnit, "Time spent retiring orphaned projections"),
            Histogram(metrics, WellKnownMetricNames.RegistrationValidatingDuration, WellKnownMetricNames.RegistrationValidatingDurationUnit, "Time spent validating definitions"),
            Histogram(metrics, WellKnownMetricNames.RegistrationApplyingDuration, WellKnownMetricNames.RegistrationApplyingDurationUnit, "Time spent applying registration changes"),
            Histogram(metrics, WellKnownMetricNames.RegistrationAdmittingDuration, WellKnownMetricNames.RegistrationAdmittingDurationUnit, "Time spent admitting a registration")
        ];
    }

    /// <summary>The phases measured only when entered.</summary>
    public enum PhaseName
    {
        /// <summary>Detecting what changed.</summary>
        Detecting = 0,

        /// <summary>Registering with the projection engine.</summary>
        Engine = 1,

        /// <summary>Establishing observer subscriptions.</summary>
        Subscribing = 2,

        /// <summary>Retiring orphaned projections.</summary>
        Retiring = 3,

        /// <summary>Validating definitions.</summary>
        Validating = 4,

        /// <summary>Applying registration changes.</summary>
        Applying = 5,

        /// <summary>Admitting a registration.</summary>
        Admitting = 6
    }

    /// <summary>Gets the explicit bucket boundaries in seconds.</summary>
    internal static IReadOnlyList<double> DurationBuckets { get; } = Array.AsReadOnly<double>([0.001, 0.005, 0.01, 0.025, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 30, 60, 120]);

    /// <inheritdoc/>
    public void Received(RegistrationKind kind, int definitions)
    {
        RecordCount(_received, 1, _kindValues.GetValueOrDefault(kind, string.Empty));
        RecordCount(_definitions, definitions, _kindValues.GetValueOrDefault(kind, string.Empty));
    }

    /// <inheritdoc/>
    public void Outcome(RegistrationKind kind, KernelRegistrationOutcome outcome) =>
        RecordCount(_outcomes, 1, _kindValues.GetValueOrDefault(kind, string.Empty), _outcomeValues.GetValueOrDefault(outcome, string.Empty));

    /// <inheritdoc/>
    public void DeferredCompletion(RegistrationKind kind, bool applied) =>
        RecordCount(_deferredCompletions, 1, _kindValues.GetValueOrDefault(kind, string.Empty), applied ? "applied" : "failed");

    /// <inheritdoc/>
    public void Duration(RegistrationKind kind, TimeSpan elapsed) => RecordDuration(_duration, kind, elapsed);

    /// <inheritdoc/>
    public void Phase(RegistrationKind kind, PhaseName phase, TimeSpan elapsed) => RecordDuration(_phases[(int)phase], kind, elapsed);

    /// <summary>Starts measuring an entered phase.</summary>
    /// <param name="telemetry">The optional recorder.</param>
    /// <param name="kind">The registration kind.</param>
    /// <param name="phase">The entered phase.</param>
    /// <param name="clock">The optional clock.</param>
    /// <returns>The scope that records the elapsed time.</returns>
    internal static PhaseScope StartPhase(IRegistrationTelemetry? telemetry, RegistrationKind kind, PhaseName phase, TimeProvider? clock = null) =>
        new(telemetry, kind, phase, clock ?? TimeProvider.System);

    /// <summary>Starts measuring the time to answer a request.</summary>
    /// <param name="telemetry">The optional recorder.</param>
    /// <param name="kind">The registration kind.</param>
    /// <param name="clock">The optional clock.</param>
    /// <returns>The scope that records the elapsed time.</returns>
    internal static PhaseScope StartDuration(IRegistrationTelemetry? telemetry, RegistrationKind kind, TimeProvider? clock = null) =>
        new(telemetry, kind, null, clock ?? TimeProvider.System);

    static HistogramMetricRecorder<double> Histogram(MetricSet metrics, string name, string unit, string description) =>
        metrics.ConventionOnlyHistogram(name, unit, description, DurationBuckets);

    static void RecordCount(MetricInstrument<long, CounterMetricRecorder<long>> counter, long value, string kind, string? outcome = null)
    {
        try
        {
            if (outcome is null)
            {
                counter.Record(value, kind);
            }
            else
            {
                counter.Record(value, kind, outcome);
            }
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // A listener failure must not affect a registration.
        }
    }

    static void RecordDuration(HistogramMetricRecorder<double> recorder, RegistrationKind kind, TimeSpan elapsed)
    {
        var tags = new TagList { { WellKnownTelemetryAttributes.RegistrationKind, _kindValues.GetValueOrDefault(kind, string.Empty) } };
        try
        {
            recorder.Record(elapsed.TotalSeconds, in tags);
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            // A listener failure must not affect a registration.
        }
    }

    /// <summary>Measures elapsed time until disposal, including exception paths.</summary>
    /// <param name="telemetry">The optional recorder.</param>
    /// <param name="kind">The registration kind.</param>
    /// <param name="phase">The entered phase, or null for total duration.</param>
    /// <param name="clock">The monotonic clock.</param>
    internal readonly struct PhaseScope(IRegistrationTelemetry? telemetry, RegistrationKind kind, PhaseName? phase, TimeProvider clock) : IDisposable
    {
        readonly long _started = telemetry is null ? 0 : clock.GetTimestamp();

        /// <inheritdoc/>
        public void Dispose()
        {
            if (telemetry is null)
            {
                return;
            }

            var elapsed = clock.GetElapsedTime(_started);
            if (phase is { } phaseName)
            {
                telemetry.Phase(kind, phaseName, elapsed);
            }
            else
            {
                telemetry.Duration(kind, elapsed);
            }
        }
    }

    /// <summary>Tracks the first registration handshake, independently of the stream lifetime.</summary>
    /// <param name="telemetry">The registration recorder.</param>
    /// <param name="kind">The observer kind.</param>
    internal sealed class StreamHandshake(IRegistrationTelemetry telemetry, RegistrationKind kind)
    {
        readonly object _gate = new();
        long? _started;
        bool _answered;

        /// <summary>Receives the first register message.</summary>
        internal void Receive()
        {
            lock (_gate)
            {
                if (_started is not null || _answered)
                {
                    return;
                }

                _started = TimeProvider.System.GetTimestamp();
            }

            telemetry.Received(kind, 1);
        }

        /// <summary>Records the first terminal result.</summary>
        /// <param name="outcome">The result of the handshake.</param>
        internal void Complete(KernelRegistrationOutcome outcome)
        {
            long started;
            lock (_gate)
            {
                if (_answered)
                {
                    return;
                }

                _answered = true;
                if (_started is not { } timestamp)
                {
                    return;
                }

                started = timestamp;
            }

            var elapsed = TimeProvider.System.GetElapsedTime(started);
            telemetry.Outcome(kind, outcome);
            telemetry.Duration(kind, elapsed);
        }
    }
}
