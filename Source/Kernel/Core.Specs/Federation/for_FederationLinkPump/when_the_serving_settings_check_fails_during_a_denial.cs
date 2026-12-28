// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_the_serving_settings_check_fails_during_a_denial : given.a_dialing_link_pump
{
    TimeSpan? _delay;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
        _clock.Advance(_timing.DeniedBackoff - TimeSpan.FromSeconds(1));
        _registry.GetBindings().Returns(_ => Task.FromException<IReadOnlyList<FederationBindingState>>(new InvalidOperationException("The binding store is unavailable")));
        _registry.ClearReceivedCalls();
    }

    async Task Because() => _delay = await _dialPump.Step(CancellationToken.None);

    [Fact] void should_attempt_to_read_the_binding() =>
        _registry.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IFederationRegistry.GetBindings)).ShouldEqual(1);

    [Fact] void should_keep_serving_on_the_same_connection() =>
        (_serve.CallTokens().Single().IsCancellationRequested, _dialClients.Closed).ShouldEqual((false, 0));

    [Fact] void should_not_pull_during_the_denial() => _pull.Requests.Count.ShouldEqual(1);
    [Fact] void should_keep_the_denial_deadline() => _delay.ShouldEqual(TimeSpan.FromSeconds(1));
}
