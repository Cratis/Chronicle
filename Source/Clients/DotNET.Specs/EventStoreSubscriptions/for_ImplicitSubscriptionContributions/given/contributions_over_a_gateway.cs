// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.EventStoreSubscriptions.for_ImplicitSubscriptionContributions.given;

public class contributions_over_a_gateway : Specification
{
    private protected IContributionGateway _gateway;
    protected bool _supported;
    protected string _registrant;
    protected EventStoreSubscriptionDefinition _definition;

    void Establish()
    {
        _gateway = Substitute.For<IContributionGateway>();
        _supported = true;
        _registrant = "app";
        _definition = new("other", "other", [new EventTypeId("first")]);
    }

    private protected ImplicitSubscriptionContributions Create() => new(_gateway, () => _supported, _registrant);

    private protected static ContributionResult Answer(bool accepted, ContributionRefusal refusal = ContributionRefusal.None) => new(accepted, refusal, [], true);
}
