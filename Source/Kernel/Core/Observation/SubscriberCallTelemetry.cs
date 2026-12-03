// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation;

/// <summary>Records subscriber-call duration on the shared Chronicle meter.</summary>
/// <param name="meter">The shared meter.</param>
internal sealed class SubscriberCallTelemetry(Meter meter) : ISubscriberCallTelemetry
{
    static readonly double[] _buckets = [0.01, 0.05, 0.1, 0.25, 0.5, 1, 2.5, 5, 10, 15, 30, 60];

    readonly HistogramMetricRecorder<double> _duration = new MetricSet(meter, MetricNames.Convention).ConventionOnlyHistogram(
        WellKnownMetricNames.ObserverSubscriberCallDuration,
        WellKnownMetricNames.ObserverSubscriberCallDurationUnit,
        "Time the kernel waits for an observer subscriber call after dispatch",
        _buckets);

    /// <inheritdoc/>
    public void Record(EventStoreName eventStore, ObserverType observerType, string outcome, TimeSpan duration)
    {
        var tags = new TagList
        {
            { WellKnownTelemetryAttributes.EventStoreName, eventStore.Value },
            { WellKnownTelemetryAttributes.ObserverType, ObserverTelemetryValues.For(observerType) },
            { WellKnownTelemetryAttributes.ObserverSubscriberCallOutcome, outcome }
        };
        _duration.Record(duration.TotalSeconds, in tags);
    }

    /// <summary>Resolves the optional recorder without failing activation if metric creation throws.</summary>
    /// <param name="services">The activation's service provider.</param>
    /// <returns>The recorder when available.</returns>
    internal static ISubscriberCallTelemetry? Resolve(IServiceProvider services)
    {
        try
        {
            return services.GetService<ISubscriberCallTelemetry>();
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            return null;
        }
    }

    /// <summary>Recovers the type for a prepared step whose arguments are no longer in memory.</summary>
    /// <param name="storage">The storage with the silo-local observer definition registry.</param>
    /// <param name="key">The prepared step's observer key.</param>
    /// <returns>The registered type, or unknown if the definition cannot be read.</returns>
    internal static async ValueTask<ObserverType> ReadObserverType(IStorage storage, ObserverKey key)
    {
        try
        {
            var definition = await storage.GetEventStore(key.EventStore).Observers.Get(key.ObserverId);
            return definition.Type;
        }
        catch (Exception exception) when (ObservationOnlyFailures.CanBeContained(exception))
        {
            return ObserverType.Unknown;
        }
    }
}
