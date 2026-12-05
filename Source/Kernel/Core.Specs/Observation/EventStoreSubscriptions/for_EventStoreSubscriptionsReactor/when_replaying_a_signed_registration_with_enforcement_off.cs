// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor;

public class when_replaying_a_signed_registration_with_enforcement_off : given.a_reactor_with_a_signed_event
{
    protected override bool EnforceStoreEntitlements => false;

    protected override Task<IEventCursor> ReadPredecessor() => throw new InvalidOperationException("History is unavailable.");

    Task Because() => _reactor.Added(_signed, _context);

    [Fact] void should_apply_the_definition_without_recording_a_creator() => CreatorRecorded().ShouldBeNull();
    [Fact] void should_not_read_history() => _sequence.ReceivedCalls().ShouldBeEmpty();
}
