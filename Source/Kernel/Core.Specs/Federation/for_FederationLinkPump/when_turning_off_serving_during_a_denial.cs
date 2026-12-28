// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_turning_off_serving_during_a_denial : given.a_dialing_link_pump
{
    TimeSpan? _delay;

    async Task Establish()
    {
        UseRuntimeDialSettings(DialSettings(serve: true));
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        _delay = await _dialPump.Step(CancellationToken.None);
        await _serve.WhenCalls(1);
        UseRuntimeDialSettings(DialSettings(serve: false));
    }

    async Task Because()
    {
        var refreshDue = _clock.GetUtcNow() + TimeSpan.FromSeconds(15);
        while (_delay is { } delay && _clock.GetUtcNow() + delay <= refreshDue)
        {
            _clock.Advance(delay);
            _delay = await _dialPump.Step(CancellationToken.None);
            if (_serve.CallTokens().Single().IsCancellationRequested || _delay <= TimeSpan.Zero)
            {
                break;
            }
        }
    }

    [Fact] void should_stop_serving_by_the_next_scheduled_check() => _serve.CallTokens().Single().IsCancellationRequested.ShouldBeTrue();
    [Fact] void should_not_close_the_link() => _dialClients.Closed.ShouldEqual(0);
    [Fact] void should_not_pull_during_the_denial() => _pull.Requests.Count.ShouldEqual(1);
}
