// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_certificate_checks_fail_repeatedly_during_a_denial : given.a_dialing_link_pump
{
    int _warningsAtDenial;

    async Task Establish()
    {
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        _warningsAtDenial = _dialLogger.Warnings;
        _dialClients.SerialLookup = () => Task.FromException<string?>(new InvalidOperationException("The identity store is unavailable"));
    }

    async Task Because()
    {
        for (var probe = 0; probe < 3; probe++)
        {
            _clock.Advance(TimeSpan.FromSeconds(2));
            await _dialPump.Step(CancellationToken.None);
        }
    }

    [Fact] void should_warn_about_the_failed_checks_once() => (_dialLogger.Warnings - _warningsAtDenial).ShouldEqual(1);
}
