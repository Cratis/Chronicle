// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.Metrics;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Observation;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Diagnostics.Load.for_GrainCallLoadOutgoingFilter;

public class when_a_call_is_made : Specification
{
    readonly TaskCompletionSource _answer = new();
    Meter _meter;
    KernelLoad _load;
    GrainCallLoadOutgoingFilter _filter;
    IOutgoingGrainCallContext _context;
    Task _call;
    int _pendingWhileWaiting;
    int _pendingAfterwards;
    string _eventStore;
    PendingOperationScrape.Sample _operation;

    void Establish()
    {
        _meter = new Meter(nameof(when_a_call_is_made));
        _load = new KernelLoad(Options.Create(new ChronicleOptions()), NullLogger<KernelLoad>.Instance, _meter, new ManualTimeProvider());
        _filter = new GrainCallLoadOutgoingFilter(_load);
        _context = Substitute.For<IOutgoingGrainCallContext>();
        _context.InterfaceMethod.Returns(typeof(IObserver).GetMethod(nameof(IObserver.GetSubscription)));
        _context.TargetId.Returns(GrainId.Create("observer", "observer-id#the-store#the-namespace#event-log"));
        _context.SourceId.Returns((GrainId?)GrainId.Create("caller-type", "private-caller-key"));
        _context.Invoke().Returns(_ => _answer.Task);
    }

    async Task Because()
    {
        _call = _filter.Invoke(_context);
        _pendingWhileWaiting = _load.Report().Grains.Single().Pending;
        _eventStore = _load.Report().Grains.Single().EventStore;
        _operation = PendingOperationScrape.Read(_meter).Single();
        _answer.SetResult();
        await _call;
        _pendingAfterwards = _load.Report().Grains.Single().Pending;
    }

    void Destroy() => _meter.Dispose();

    [Fact] void should_record_the_method() => _operation.Method.ShouldEqual(nameof(IObserver.GetSubscription));
    [Fact] void should_record_the_calling_grain_type() => _operation.Caller.ShouldEqual("caller-type");
    [Fact] void should_count_the_call_as_pending_while_waiting() => _pendingWhileWaiting.ShouldEqual(1);
    [Fact] void should_name_the_event_store_of_the_grain() => _eventStore.ShouldEqual("the-store");
    [Fact] void should_stop_counting_once_it_is_answered() => _pendingAfterwards.ShouldEqual(0);
}
