// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationInbox.when_getting_the_resume_point;

public class and_the_newest_federated_event_is_from_another_logical_source : given.an_inbox
{
    FederationResumePoint? _resumePoint;

    void Establish()
    {
        AddFederatedEvent(0, "remote", 40, _binding.LogicalSource);
        AddFederatedEvent(2, "remote", 41, _binding.LogicalSource);
        AddFederatedEvent(5, "another-store", 90, "other");
        AddNonFederatedEvent(519);
    }

    async Task Because() => _resumePoint = await _inbox.GetResumePoint(_binding);

    [Fact] void should_resume_from_the_newest_event_with_the_bindings_logical_source() => _resumePoint.ShouldEqual(new FederationResumePoint("remote", 41));
}
