// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.when_recording;

public class with_a_forged_creator : given.a_reactor_with_a_signed_event
{
    async Task Because() => await _reactor.Added(_signed with { Creator = new("issuer", "someone-else") }, _context);

    [Fact] void should_record_no_creator() => CreatorRecorded().ShouldBeNull();
}
