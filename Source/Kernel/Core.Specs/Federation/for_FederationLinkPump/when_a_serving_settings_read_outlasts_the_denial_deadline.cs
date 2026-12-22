// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_serving_settings_read_outlasts_the_denial_deadline : given.a_dialing_link_pump
{
    static readonly TimeSpan _remaining = TimeSpan.FromMilliseconds(500);
    TimeSpan? _delay;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
        _clock.Advance(_timing.DeniedBackoff - _remaining);
        var pending = new TaskCompletionSource<IReadOnlyList<FederationBindingState>>(TaskCreationOptions.RunContinuationsAsynchronously);
        _registry.GetBindings().Returns(_ => pending.Task, _ => Task.FromResult<IReadOnlyList<FederationBindingState>>([_binding]));
    }

    async Task Because()
    {
        var probe = _dialPump.Step(CancellationToken.None);
        await _clock.WaitForPendingTimer();
        _clock.Advance(_remaining);
        _delay = await probe.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        if (_delay == TimeSpan.Zero)
        {
            await _dialPump.Step(CancellationToken.None);
        }
    }

    [Fact] void should_schedule_an_immediate_retry() => _delay.ShouldEqual(TimeSpan.Zero);
    [Fact] void should_pull_at_the_deadline_without_interrupting_serving() =>
        (_pull.Requests.Count, _serve.CallTokens().Single().IsCancellationRequested).ShouldEqual((2, false));
}
