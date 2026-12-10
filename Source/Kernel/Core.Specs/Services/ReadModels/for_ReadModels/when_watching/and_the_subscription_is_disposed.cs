// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Linq;
using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.Projections;
using Grpc.Core;
using ProtoBuf.Grpc;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels.when_watching;

public class and_the_subscription_is_disposed : given.all_dependencies
{
    static readonly TimeSpan _deadline = TimeSpan.FromSeconds(5);

    readonly CancellationTokenSource _call = new();
    readonly TaskCompletionSource _subscribed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _released = new(TaskCreationOptions.RunContinuationsAsynchronously);
    IProjectionChangesetNotifier _notifier;
    IReadModelChangesetSubscriber _subscriber;
    Guid _subscriptionId;

    void Establish()
    {
        _notifier = Substitute.For<IProjectionChangesetNotifier>();
        _subscriber = Substitute.For<IReadModelChangesetSubscriber>();
        _grainFactory.GetGrain<IProjectionChangesetNotifier>(Arg.Any<string>()).Returns(_notifier);
        _grainFactory.GetGrain<IReadModelChangesetSubscriber>(Arg.Any<string>()).Returns(_subscriber);
        _changesetMediator.When(_ => _.Subscribe(Arg.Any<Guid>(), Arg.Any<ChangesetForwarder>()))
            .Do(call => _subscriptionId = call.Arg<Guid>());
        _changesetMediator.When(_ => _.Unsubscribe(Arg.Is<Guid>(id => id == _subscriptionId)))
            .Do(_ => _released.TrySetResult());
    }

    async Task Because()
    {
        var request = new WatchRequest
        {
            EventStore = "test-store",
            Namespace = "test-namespace",
            ReadModelIdentifier = "test-read-model",
            EventSequenceId = "event-log"
        };
        using var watch = _service.Watch(request, new CallContext(new CallOptions(cancellationToken: _call.Token)))
            .Subscribe(
                change =>
                {
                    if (change.Subscribed) _subscribed.TrySetResult();
                },
                error => _subscribed.TrySetException(error));
        await _subscribed.Task.WaitAsync(_deadline);
    }

    [Fact]
    async Task should_release_the_notifier_and_mediator_subscriptions()
    {
        await _released.Task.WaitAsync(_deadline);
        await _notifier.Received(1).Unsubscribe(_subscriber);
    }

    void Destroy()
    {
        _call.Cancel();
        _call.Dispose();
    }
}
