// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reactive.Disposables;
using System.Reactive.Linq;
using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts;
using Cratis.Chronicle.Contracts.Observation;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_the_connection_is_re_established;

public class and_it_drops_again_while_registering : given.a_paced_reactor_registry
{
    readonly TaskCompletionSource<IServices> _interruptedServices = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _interruptedStartAsked = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _subscribedAgain = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _requests;
    int _subscriptions;

    protected override ValueTask<IServices> ResolveServices(CancellationToken cancellationToken)
    {
        if (Interlocked.Increment(ref _requests) != 2)
        {
            return base.ResolveServices(cancellationToken);
        }

        _interruptedStartAsked.TrySetResult();
        return new(_interruptedServices.Task);
    }

    protected override IObservable<EventsToObserve> Observe() => Observable.Create<EventsToObserve>(_ =>
    {
        if (Interlocked.Increment(ref _subscriptions) == 2)
        {
            _subscribedAgain.TrySetResult();
        }

        return Disposable.Empty;
    });

    Task Establish() => _reactors.Register<Watching>().WaitAsync(Deadline, TimeProvider.System);

    async Task Because()
    {
        // Each reconnect runs a registration pass; the first one is still waiting for its services when the
        // connection drops again, and resumes only after the next pass has begun.
        _connectionLifecycle.OnDisconnected += Raise.Event<Disconnected>();
        var interrupted = _reactors.Register();
        await _interruptedStartAsked.Task.WaitAsync(Deadline, TimeProvider.System);

        _connectionLifecycle.OnDisconnected += Raise.Event<Disconnected>();
        _interruptedServices.SetResult(_services);
        var latest = _reactors.Register();
        await _subscribedAgain.Task.WaitAsync(Deadline, TimeProvider.System);
        await Task.WhenAll(interrupted, latest).WaitAsync(Deadline, TimeProvider.System);
    }

    [Fact] void should_subscribe_on_the_latest_connection() => Volatile.Read(ref _subscriptions).ShouldEqual(2);
    [Fact] void should_ask_for_services_for_every_attempt() => Volatile.Read(ref _requests).ShouldEqual(3);

    class Watching : IReactor
    {
        public void Handle(Started @event) { }
    }
}
