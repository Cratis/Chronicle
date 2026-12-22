// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_certificate_probes_overlap_during_denial : given.a_dialing_link_pump
{
    int _identityReads;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
    }

    async Task Because()
    {
        var serial = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _dialClients.SerialLookup = () =>
        {
            Interlocked.Increment(ref _identityReads);
            return serial.Task;
        };

        var first = _dialPump.Step(CancellationToken.None);
        var second = _dialPump.Step(CancellationToken.None);
        serial.SetResult(_dialClients.Serial);
        await Task.WhenAll(first, second);
    }

    [Fact] void should_share_the_pending_identity_read() => _identityReads.ShouldEqual(1);
}
