// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_certificate_lookup_never_completes_during_denial : given.a_dialing_link_pump
{
    TimeSpan? _delay;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
        _clock.Advance(_timing.DeniedBackoff - _timing.PollInterval);
        var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dialClients.SerialLookup = () => pending.Task;
    }

    async Task Because()
    {
        var probe = _dialPump.Step(CancellationToken.None);
        await _clock.WaitForPendingTimer();
        _clock.Advance(_timing.PollInterval);
        var delay = await probe.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        if (delay == TimeSpan.Zero)
        {
            _delay = await _dialPump.Step(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        }
    }

    [Fact] void should_resume_pulling_on_the_serving_connection() => (_pull.Requests.Count, _dialClients.Closed).ShouldEqual((2, 0));
    [Fact] void should_schedule_the_next_poll() => _delay.ShouldEqual(_timing.PollInterval);
}
