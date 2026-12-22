// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_a_denied_dialer_is_given_a_new_certificate : given.a_dialing_link_pump
{
    int _pullsWhileDenied;
    int _pullsAfterTheNewCertificate;
    int _connectionsAfterTheNewCertificate;

    void Establish()
    {
        _serve.Script.Add(new ServePullRequest { RequestId = 1, FromSequenceNumber = 0, Limit = 10, EventTypes = ["type-a"] });
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
    }

    async Task Because()
    {
        await _dialPump.Step(CancellationToken.None);
        var pullsAfterTheDenial = _pull.Requests.Count;
        await _dialPump.Step(CancellationToken.None);
        _pullsWhileDenied = _pull.Requests.Count - pullsAfterTheDenial;

        _dialClients.Serial = "serial-2";
        await _dialPump.Step(CancellationToken.None);
        _pullsAfterTheNewCertificate = _pull.Requests.Count - pullsAfterTheDenial;
        _connectionsAfterTheNewCertificate = _dialClients.Created;
    }

    [Fact] void should_not_pull_while_the_certificate_is_the_one_that_was_denied() => _pullsWhileDenied.ShouldEqual(0);
    [Fact] void should_pull_at_once_with_the_new_certificate() => _pullsAfterTheNewCertificate.ShouldEqual(1);
    [Fact] void should_connect_again_with_the_new_certificate() => _connectionsAfterTheNewCertificate.ShouldEqual(2);
}
