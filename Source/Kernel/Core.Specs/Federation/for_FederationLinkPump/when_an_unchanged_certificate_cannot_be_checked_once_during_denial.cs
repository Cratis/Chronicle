// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Federation;

namespace Cratis.Chronicle.Federation.for_FederationLinkPump;

public class when_an_unchanged_certificate_cannot_be_checked_once_during_denial : given.a_dialing_link_pump
{
    int _bindingReads;
    bool _servingWasInterrupted;
    TimeSpan? _delayAfterFailedProbe;

    async Task Establish()
    {
        _serve.Script.Add(new ServePullRequest { RequestId = 1, FromSequenceNumber = 0, Limit = 10, EventTypes = ["type-a"] });
        _pull.Enqueue(given.FakePull.WithStatus(FederatedEventBatchStatus.Denied));
        await _dialPump.Step(CancellationToken.None);
        await _serve.WhenReceived(1);
        _clock.Advance(TimeSpan.FromSeconds(2));
        await _dialPump.Step(CancellationToken.None);

        // The failing probe is the last one before the retry. Its delay must honor the original deadline.
        _clock.Advance(_timing.DeniedBackoff - TimeSpan.FromSeconds(2.5));
        _dialClients.SerialLookup = () => Task.FromException<string?>(new InvalidOperationException("The identity store is unavailable"));
    }

    async Task Because()
    {
        _delayAfterFailedProbe = await _dialPump.Step(CancellationToken.None);

        _bindingReads = _registry.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IFederationRegistry.GetBindings));
        _servingWasInterrupted = _serve.CallTokens().Single().IsCancellationRequested;
    }

    [Fact] void should_reread_the_binding_only_for_the_due_serving_check() => _bindingReads.ShouldEqual(2);
    [Fact] void should_not_reread_subscriptions() => _subscriptions.Reads.ShouldEqual(1);
    [Fact] void should_not_pull_before_the_deadline() => _pull.Requests.Count.ShouldEqual(1);
    [Fact] void should_leave_the_serving_call_running() => _servingWasInterrupted.ShouldBeFalse();
    [Fact] void should_retry_at_the_original_deadline() => _delayAfterFailedProbe.ShouldEqual(TimeSpan.FromMilliseconds(500));
}
