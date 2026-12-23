// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_connection_arrives_after_the_step_timed_out : given.a_dialing_link_pump
{
    readonly TaskCompletionSource<IFederationPullConnection> _opening = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    TimeSpan? _delay;

    void Establish() => _dialClients.OpenConnection = () => _opening.Task;

    async Task Because()
    {
        var step = _dialPump.Step(CancellationToken.None);
        await _clock.WaitForPendingTimer();
        _clock.Advance(FederationConsumerTiming.LocalReadTimeout);
        _delay = await step.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        var lateConnection = Substitute.For<IFederationPullConnection>();
        lateConnection.Service.Returns(_pull);
        lateConnection.ServeService.Returns(_serve);
        lateConnection.When(_ => _.Dispose()).Do(_ => _closed.TrySetResult());
        _opening.SetResult(lateConnection);
        await _closed.Task.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_back_off() => _delay.ShouldEqual(_timing.InitialBackoff);
    [Fact] void should_not_exchange_events() => (_pull.Requests.Count, _serve.Calls).ShouldEqual((0, 0));
}
