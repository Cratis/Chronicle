// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber;

public class when_building_a_page_notification_fails : given.a_page_subscriber
{
    readonly List<string> _notified = [];
    ObserverSubscriberResult _result;

    void Establish()
    {
        _removeLast = false;
        _expandoObjectConverter.ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>()).Returns(call =>
            ((IDictionary<string, object?>)call.Arg<ExpandoObject>())["position"] is 2UL
                ? throw new InvalidOperationException("boom")
                : new JsonObject());
        _notifier.NotifyMany(_key.Namespace, Arg.Any<IReadOnlyList<ReadModelChangeNotification>>()).Returns(call =>
        {
            _notified.AddRange(call.Arg<IReadOnlyList<ReadModelChangeNotification>>().Select(_ => _.ReadModelKey.Value));
            return Task.CompletedTask;
        });
    }

    async Task Because() => _result = await _subscriber.OnNextPage(_events, new(null));

    [Fact] void should_handle_every_event_once() => _handled.ShouldEqual(new EventSequenceNumber[] { 1, 2, 3 });
    [Fact] void should_not_fail_the_partition() => _result.State.ShouldEqual(ObserverSubscriberState.Ok);
    [Fact] void should_advance_past_the_page() => _result.LastSuccessfulObservation.ShouldEqual((EventSequenceNumber)3UL);
    [Fact] void should_only_notify_for_the_runs_that_could_be_built() => _notified.ShouldEqual(new[] { "parent", "parent" });
}
