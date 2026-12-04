// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts;

namespace Cratis.Chronicle.Reactors.for_Reactors.when_registering;

public class and_services_are_delayed : given.a_paced_reactor_registry
{
    readonly TaskCompletionSource<IServices> _delayedServices = new(TaskCreationOptions.RunContinuationsAsynchronously);
    int _requests;
    bool _otherStartTookTheSlot;

    protected override int Slots => 1;

    protected override ValueTask<IServices> ResolveServices(CancellationToken cancellationToken) =>
        Interlocked.Increment(ref _requests) == 1
            ? new(_delayedServices.Task.WaitAsync(cancellationToken))
            : base.ResolveServices(cancellationToken);

    async Task Because()
    {
        var delayed = _reactors.Register<Delayed>();
        var second = _reactors.Register<NotDelayed>();
        await second.WaitAsync(Deadline, TimeProvider.System);
        _otherStartTookTheSlot = ReactorSubscriptions == 1 && !delayed.IsCompleted;
        _delayedServices.SetResult(_services);
        _clock.Advance(SettleTime);
        await delayed.WaitAsync(Deadline, TimeProvider.System);
    }

    [Fact] void should_let_another_start_take_the_slot() => _otherStartTookTheSlot.ShouldBeTrue();

    class Delayed : IReactor
    {
        public void Handle(Started @event) { }
    }

    class NotDelayed : IReactor
    {
        public void Handle(Started @event) { }
    }
}
