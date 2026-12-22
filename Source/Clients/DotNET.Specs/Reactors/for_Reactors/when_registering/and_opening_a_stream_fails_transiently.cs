// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation;
using Grpc.Core;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering;

public class and_opening_a_stream_fails_transiently : given.a_paced_reactor_registry
{
    Func<Task>? _reconnect;
    TimeSpan? _delay;
    int _attempts;
    int _subscriptionsAfterRegister;

    protected override int Slots => 1;

    protected override Func<double> ReconnectJitter => () => 1;

    protected override Func<TimeSpan, CancellationToken, Task> WaitBeforeReconnect => (delay, _) =>
    {
        _delay = delay;
        return Task.CompletedTask;
    };

    protected override Func<Func<Task>, Task> ScheduleReconnectWork => work =>
    {
        _reconnect = work;
        return Task.CompletedTask;
    };

    protected override IObservable<EventsToObserve> Observe() => Interlocked.Increment(ref _attempts) == 1
        ? FailOpen(new RpcException(new Status(StatusCode.Unavailable, string.Empty)))
        : base.Observe();

    protected virtual IObservable<EventsToObserve> FailOpen(RpcException exception) => throw exception;

    async Task Because()
    {
        _reactors.Add("paced", builder => builder.On<Started>(_ => { }));
        await _reactors.Discover();
        await _reactors.Register().WaitAsync(Deadline, TimeProvider.System);
        _subscriptionsAfterRegister = ReactorSubscriptions;
        if (_reconnect is { } reconnect)
        {
            await reconnect().WaitAsync(Deadline, TimeProvider.System);
        }
    }

    [Fact] public void should_complete_register_without_failing() => _subscriptionsAfterRegister.ShouldEqual(0);

    [Fact] public void should_reconnect_with_backoff()
    {
        _delay.ShouldEqual((TimeSpan?)ReconnectDelay);
        ReactorSubscriptions.ShouldEqual(1);
    }
}
