// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.


namespace Cratis.Chronicle.Observation.for_Observer;

public class when_a_reactivation_request_reaches_the_manager_with_other_retired_namespaces : given.a_gone_retired_webhook_with_a_manager
{
    void Establish()
    {
        _managerNamespaces.GetAll().Returns([_observerKey.Namespace, _otherNamespace]);
        _otherObserver.GetInformation().Returns(_ => _observer.GetInformation());
    }

    async Task Because()
    {
        _validationUnavailable = true;
        await Reregister();
        await TickReactivation(TimeSpan.FromMinutes(1));
        _validationUnavailable = false;
        _otherObserver.ClearReceivedCalls();
        await DeliverRetries();
    }

    [Fact] void should_reactivate_the_asking_namespace() => _stateStorage.State.WebhookRetirement.ShouldBeNull();
    [Fact] void should_leave_the_other_namespace_untouched() => _otherObserver.ReceivedCalls().ShouldBeEmpty();
}
