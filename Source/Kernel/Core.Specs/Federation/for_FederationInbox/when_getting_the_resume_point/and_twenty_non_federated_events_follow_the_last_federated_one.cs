// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationInbox.when_getting_the_resume_point;

public class and_twenty_non_federated_events_follow_the_last_federated_one : given.an_inbox
{
    FederationResumePoint? _resumePoint;

    void Establish()
    {
        AddFederatedEvent(3, "remote", 41, _binding.LogicalSource);
        for (ulong sequenceNumber = 4; sequenceNumber <= 23; sequenceNumber++)
        {
            AddNonFederatedEvent(sequenceNumber);
        }
    }

    async Task Because() => _resumePoint = await _inbox.GetResumePoint(_binding);

    [Fact] void should_resume_from_the_last_federated_event() => _resumePoint.ShouldEqual(new FederationResumePoint("remote", 41));
}
