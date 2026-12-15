// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Schemas;

namespace Cratis.Chronicle.Projections.for_ProjectionObserverSubscriber;

public class and_the_page_starts_unwatched : given.a_page_subscriber
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    [InlineData(null)]
    public async Task should_only_skip_the_final_state_when_the_page_ends_unwatched(bool? watcherArrives)
    {
        _removeLast = false;
        _projection.IsEventSourceKeyed.Returns(true);
        _notifier.HasSubscribers().Returns(
            _ => Task.FromResult(false),
            _ => watcherArrives is { } answer ? Task.FromResult(answer) : Task.FromException<bool>(new InvalidOperationException()));
        _cachedPipeline.ReadCurrent(Arg.Any<IReadOnlyCollection<Key>>()).Returns(Task.FromResult<IReadOnlyList<(Key Key, ExpandoObject State)>>(
            [("parent", StateAt(30)), ("child", StateAt(20))]));
        IReadOnlyList<ReadModelChangeNotification> notifications = [];
        _notifier.NotifyMany(_key.Namespace, Arg.Any<IReadOnlyList<ReadModelChangeNotification>>()).Returns(call =>
        {
            notifications = call.Arg<IReadOnlyList<ReadModelChangeNotification>>();
            return Task.CompletedTask;
        });

        await _subscriber.OnNextPage(_events, new(null));

        await _notifier.Received(2).HasSubscribers();
        Received.InOrder(() =>
        {
            _notifier.HasSubscribers();
            _cachedPipeline.Handle(_events[0]);
            _cachedPipeline.Handle(_events[1]);
            _cachedPipeline.Handle(_events[2]);
            _notifier.HasSubscribers();
        });
        if (watcherArrives != false)
        {
            notifications.Select(_ => (_.ReadModelKey.Value, _.ReadModel["position"].GetValue<ulong>()))
                .ShouldContainOnly([("parent", 30UL), ("child", 20UL)]);
            notifications.Count.ShouldEqual(2);
            notifications.Single(_ => _.ReadModelKey.Value == "parent").Change.EventSequenceNumber.ShouldEqual((EventSequenceNumber)3UL);
        }
        else
        {
            await _notifier.DidNotReceive().NotifyMany(_key.Namespace, Arg.Any<IReadOnlyList<ReadModelChangeNotification>>());
            await _cachedPipeline.DidNotReceive().ReadCurrent(Arg.Any<IReadOnlyCollection<Key>>());
            _expandoObjectConverter.DidNotReceive().ToJsonObject(Arg.Any<ExpandoObject>(), Arg.Any<JsonSchema>());
        }
    }

    static ExpandoObject StateAt(ulong position)
    {
        var state = new ExpandoObject();
        ((IDictionary<string, object?>)state)["position"] = position;
        return state;
    }
}
