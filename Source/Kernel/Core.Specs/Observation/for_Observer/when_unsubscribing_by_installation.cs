// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.for_Observer;

public class when_unsubscribing_by_installation : given.an_observer
{
    SubscriptionInstallationId _original;
    SubscriptionInstallationId _replacement;
    bool _stoppedOriginal;
    bool _keptReplacement;
    bool _stoppedReplacement;

    async Task Establish()
    {
        await Install();
        _original = (await _observer.GetSubscription()).InstallationId;
        await Install();
        _replacement = (await _observer.GetSubscription()).InstallationId;
    }

    async Task Because()
    {
        _stoppedOriginal = await _observer.UnsubscribeIfInstallation(_original);
        _keptReplacement = (await _observer.GetSubscription()).IsSubscribed;
        _stoppedReplacement = await _observer.UnsubscribeIfInstallation(_replacement);
    }

    [Fact] void should_issue_a_fresh_identifier_for_an_identical_installation() => _replacement.ShouldNotEqual(_original);
    [Fact] void should_leave_the_subscription_intact_on_a_mismatch() => (_stoppedOriginal, _keptReplacement).ShouldEqual((false, true));
    [Fact] async Task should_unsubscribe_on_a_match() => (_stoppedReplacement, (await _observer.GetSubscription()).IsSubscribed).ShouldEqual((true, false));

    Task Install() => _observer.Subscribe<IObserverSubscriber>(ObserverType.Reactor, [EventType.Unknown], SiloAddress.Zero);
}
