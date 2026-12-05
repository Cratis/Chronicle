// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load.for_GrainCallLoadOutgoingFilter;

public class when_a_subscriber_call_is_pending : Specification
{
    [Theory]
    [InlineData("match", true)]
    [InlineData("no scope", false)]
    [InlineData("empty scope", false)]
    [InlineData("different target", false)]
    [InlineData("different method", false)]
    async Task should_count_it_and_attribute_it_only_when_the_scope_matches(string scopeKind, bool hasSubject)
    {
        using var meter = new Meter(nameof(when_a_subscriber_call_is_pending));
        var time = new ManualTimeProvider();
        var load = new KernelLoad(Options.Create(new ChronicleOptions()), NullLogger<KernelLoad>.Instance, meter, time);
        var target = GrainId.Create("subscriber", "observer#event-store#namespace#log#event-source-marker#silo");
        var method = typeof(IObserverSubscriber).GetMethod(nameof(IObserverSubscriber.OnNext));
        var subject = new PendingCallSubject("observer", ObserverType.Reactor, "event-store", "namespace");
        using var scope = scopeKind switch
        {
            "no scope" => null,
            "empty scope" => PendingCallScope.Begin(),
            _ => PendingCallScope.Begin(
                subject,
                scopeKind == "different target" ? GrainId.Create("subscriber", "partition-marker") : target,
                scopeKind == "different method" ? typeof(IObserverPageSubscriber).GetMethod(nameof(IObserverPageSubscriber.OnNextPage)) : method)
        };
        var context = Substitute.For<IOutgoingGrainCallContext>();
        var answer = new TaskCompletionSource();
        context.InterfaceMethod.Returns(method);
        context.TargetId.Returns(target);
        context.SourceId.Returns((GrainId?)GrainId.Create("observer-grain", "private-caller-key"));
        context.Invoke().Returns(answer.Task);
        var call = new GrainCallLoadOutgoingFilter(load).Invoke(context);
        time.Advance(TimeSpan.FromSeconds(2));
        var pending = new List<(double Value, KeyValuePair<string, object?>[] Tags)>();
        var ages = new List<(double Value, KeyValuePair<string, object?>[] Tags)>();
        using var listener = new MeterListener();
        listener.InstrumentPublished = (instrument, current) =>
        {
            if (instrument.Meter == meter && (string.Equals(instrument.Name, WellKnownMetricNames.GrainCallsPending, StringComparison.Ordinal) ||
                string.Equals(instrument.Name, WellKnownMetricNames.GrainCallsOldestPendingAge, StringComparison.Ordinal)))
            {
                current.EnableMeasurementEvents(instrument);
            }
        };
        listener.SetMeasurementEventCallback<int>((_, value, tags, _) => pending.Add((value, tags.ToArray())));
        listener.SetMeasurementEventCallback<double>((_, value, tags, _) => ages.Add((value, tags.ToArray())));
        listener.Start();
        listener.RecordObservableInstruments();
        var operation = PendingOperationScrape.Read(meter).Single();
        answer.SetResult();
        await call;
        listener.RecordObservableInstruments();

        operation.ShouldEqual(new PendingOperationScrape.Sample(nameof(IObserverSubscriber.OnNext), "observer-grain", hasSubject ? "event-store" : null, 1));
        pending.Select(_ => _.Value).ShouldEqual(new double[] { 1, 0 });
        ages.Select(_ => _.Value).ShouldEqual(new double[] { 2, 0 });
        var expected = new Dictionary<string, object?> { [WellKnownTelemetryAttributes.GrainType] = nameof(IObserverSubscriber) };
        if (hasSubject) expected.Add(WellKnownTelemetryAttributes.EventStoreName, subject.EventStore.Value);
        foreach (var (_, tags) in pending.Concat(ages)) tags.ShouldEqual(expected);
    }
}
