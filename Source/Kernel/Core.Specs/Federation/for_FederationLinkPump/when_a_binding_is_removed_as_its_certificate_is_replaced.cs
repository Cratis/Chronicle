// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_binding_is_removed_as_its_certificate_is_replaced : given.a_dialing_link_pump
{
    TimeSpan? _delay;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        _dialClients.Serial = "serial-2";
        _registry.GetBindings().Returns(Task.FromResult<IReadOnlyList<FederationBindingState>>([]));
        _clock.Advance(_timing.PollInterval);
    }

    async Task Because() => _delay = await _dialPump.Step(CancellationToken.None);

    [Fact] void should_not_pull_for_the_removed_binding() => _pull.Requests.Count.ShouldEqual(1);
    [Fact] void should_close_without_reconnecting() => (_dialClients.Closed, _dialClients.Created).ShouldEqual((1, 1));
    [Fact] void should_stop_polling() => _delay.ShouldBeNull();
}
