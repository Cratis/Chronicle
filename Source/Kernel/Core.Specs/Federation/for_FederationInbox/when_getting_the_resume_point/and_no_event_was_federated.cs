// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationInbox.when_getting_the_resume_point;

public class and_no_event_was_federated : given.an_inbox
{
    FederationResumePoint? _resumePoint;

    void Establish()
    {
        for (ulong sequenceNumber = 0; sequenceNumber < 30; sequenceNumber++)
        {
            AddNonFederatedEvent(sequenceNumber);
        }
    }

    async Task Because() => _resumePoint = await _inbox.GetResumePoint(_binding);

    [Fact] void should_have_no_resume_point() => _resumePoint.ShouldBeNull();
}
