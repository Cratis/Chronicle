// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptions.when_adding;

public class with_the_requested_types_only_contributed_by_an_owner : given.a_service_with_contribution_history
{
    void Establish() => CommitContribution();

    Task Because() => _service.Add(Registration(_x));

    [Fact] void should_append_the_requested_types_as_a_legacy_registration() => AppendedRegistrations().Single().EventTypes.ShouldContainOnly(_x);
    [Fact] void should_append_the_registration_for_the_requested_source() => AppendedRegistrations().Single().SourceEventStore.Value.ShouldEqual(Source);
}
