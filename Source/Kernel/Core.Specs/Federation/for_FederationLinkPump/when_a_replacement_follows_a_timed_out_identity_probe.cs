// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_replacement_follows_a_timed_out_identity_probe : given.a_dialing_link_pump
{
    readonly TaskCompletionSource<string?> _abandoned = new(TaskCreationOptions.RunContinuationsAsynchronously);

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        _clock.Advance(_timing.PollInterval);
        _dialClients.SerialLookup = () => _abandoned.Task;
        var probe = _dialPump.Step(CancellationToken.None);
        await _clock.WaitForPendingTimer();
        _clock.Advance(_timing.DeniedServingCheckInterval - _timing.PollInterval);
        await probe.WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

        _dialClients.SerialLookup = null;
        _dialClients.Serial = "serial-2";
    }

    async Task Because() => await _dialPump.Step(CancellationToken.None).WaitAsync(TimeSpan.FromSeconds(10), TimeProvider.System);

    void Destroy() => _abandoned.TrySetException(new InvalidOperationException("The timed-out identity lookup failed later"));

    [Fact] void should_retry_on_the_new_certificate_without_the_original_lookup() => (_dialClients.Created, _pull.Requests.Count).ShouldEqual((2, 2));
}
