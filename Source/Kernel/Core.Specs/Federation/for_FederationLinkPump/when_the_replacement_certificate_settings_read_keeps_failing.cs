// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_the_replacement_certificate_settings_read_keeps_failing : given.a_dialing_link_pump
{
    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
        _dialClients.Serial = "serial-2";
        _registry.GetBindings().Returns(_ => Task.FromException<IReadOnlyList<FederationBindingState>>(new InvalidOperationException("The binding store is unavailable")));
        _registry.ClearReceivedCalls();
    }

    async Task Because()
    {
        for (var step = 0; step < 3; step++)
        {
            _clock.Advance(_timing.PollInterval);
            await _dialPump.Step(CancellationToken.None);
        }
    }

    [Fact] void should_throttle_settings_reads() =>
        _registry.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IFederationRegistry.GetBindings)).ShouldEqual(1);

    [Fact] void should_keep_serving_without_pulling() =>
        (_pull.Requests.Count, _dialClients.Closed, _serve.CallTokens().Single().IsCancellationRequested).ShouldEqual((1, 0, false));
}
