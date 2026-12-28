// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_polling_after_denial_with_a_stalled_certificate_lookup : given.a_dialing_link_pump
{
    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
        _clock.Advance(_timing.DeniedBackoff - _timing.PollInterval);
        var pending = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dialClients.SerialLookup = () => pending.Task;

        var probe = _dialPump.Step(CancellationToken.None);
        await _clock.WaitForPendingTimer();
        _clock.Advance(_timing.PollInterval);
        await probe.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        await _dialPump.Step(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
        _clock.Advance(_timing.PollInterval);
    }

    async Task Because()
    {
        var poll = _dialPump.Step(CancellationToken.None);
        if (!poll.IsCompleted)
        {
            await _clock.WaitForPendingTimer();
            _clock.Advance(_timing.PollInterval);
        }

        await poll.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);
    }

    [Fact] void should_keep_pulling_on_the_serving_connection() =>
        (_pull.Requests.Count, _dialClients.Closed).ShouldEqual((3, 0));
}
