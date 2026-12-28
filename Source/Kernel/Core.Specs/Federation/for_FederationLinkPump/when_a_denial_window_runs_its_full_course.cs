// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_denial_window_runs_its_full_course : given.a_dialing_link_pump
{
    DateTimeOffset _deadline;
    TimeSpan? _delay;

    async Task Establish()
    {
        UseRuntimeDialSettings(DialSettings(serve: true));
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        _deadline = _clock.GetUtcNow() + _timing.DeniedBackoff;
        _delay = await _dialPump.Step(CancellationToken.None);
        _registry.ClearReceivedCalls();
    }

    async Task Because()
    {
        while (_delay is { } delay && delay > TimeSpan.Zero && _clock.GetUtcNow() + delay < _deadline)
        {
            _clock.Advance(delay);
            _delay = await _dialPump.Step(CancellationToken.None);
        }
    }

    [Fact] void should_only_read_dial_settings_at_the_serving_interval() =>
        _registry.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IFederationRegistry.GetToldDial)).ShouldEqual(5);

    [Fact] void should_only_read_the_binding_at_the_serving_interval() =>
        _registry.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IFederationRegistry.GetBindings)).ShouldEqual(5);

    [Fact] void should_not_reread_subscriptions() => _subscriptions.Reads.ShouldEqual(1);
}
