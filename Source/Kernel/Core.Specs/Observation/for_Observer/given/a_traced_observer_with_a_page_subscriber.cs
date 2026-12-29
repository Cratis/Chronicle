// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics;
using Cratis.Traces;

namespace Cratis.Chronicle.Observation.for_Observer.given;

public class a_traced_observer_with_a_page_subscriber : an_observer_with_a_page_subscriber
{
    protected readonly List<Activity> _activities = [];
    readonly ActivitySource _source = new($"Chronicle.Observer.Specs.{Guid.NewGuid():N}");
    ActivityListener _listener;

    protected IEnumerable<Activity> Pages => _activities.Where(_ => _.OperationName == "cratis.chronicle.observer.deliver_page");
    protected IEnumerable<Activity> Settlements => _activities.Where(_ => _.OperationName == "cratis.chronicle.observer.handle");

    protected override IActivitySource<Observer> CreateActivitySource() => new ActivitySource<Observer>(_source);

    void Establish()
    {
        _listener = new ActivityListener
        {
            ShouldListenTo = source => source.Name == _source.Name,
            Sample = (ref _) => ActivitySamplingResult.AllDataAndRecorded,
            ActivityStopped = activity => _activities.Add(activity)
        };
        ActivitySource.AddActivityListener(_listener);
    }

    protected async Task HandlePageForTwoPartitions()
    {
        using var caller = new Activity("caller")
            .SetParentId(ActivityTraceId.CreateRandom(), ActivitySpanId.CreateRandom(), ActivityTraceFlags.Recorded)
            .Start();
        await _observer.HandlePage([new("A", [EventAt(10UL)]), new("B", [EventAt(11UL)])]);
    }

    void Destroy()
    {
        _listener.Dispose();
        _source.Dispose();
    }
}
