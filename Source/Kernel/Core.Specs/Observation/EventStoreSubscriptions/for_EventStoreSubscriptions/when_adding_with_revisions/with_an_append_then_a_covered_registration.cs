// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding_with_revisions;

public class with_an_append_then_a_covered_registration : given.a_pinned_registration
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_report_the_first_commit_independently_of_readiness_and_not_issue_a_revision_for_the_covered_add(bool ready)
    {
        _observer.IsSubscriptionEstablished().Returns(ready);
        var activation = Guid.NewGuid();
        _manager.GetTouch(new("subscription")).Returns((activation, 0UL));

        var first = (await _service.AddWithRevisions(_request)).Subscriptions.Single();
        var second = (await _service.AddWithRevisions(_request)).Subscriptions.Single();

        first.Ready.ShouldEqual(ready);
        first.Revision.ShouldNotBeNull();
        first.Revision!.SequenceNumber.ShouldEqual(first.Revision.LifetimeStart);
        first.Revision.ManagerActivationId.ShouldEqual(activation.ToString("D"));
        second.Revision.ShouldBeNull();
        RegistrationEvents().ShouldEqual(1);
        await _manager.Received(1).TryTouch(new("subscription"), (EventSequenceNumber)first.Revision.SequenceNumber);
    }
}
