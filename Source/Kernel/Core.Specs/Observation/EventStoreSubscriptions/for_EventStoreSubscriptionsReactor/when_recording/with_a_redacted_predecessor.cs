// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsReactor.when_recording;

public class with_a_redacted_predecessor : given.a_reactor_with_a_signed_event
{
    async Task Because()
    {
        // A later event reusing a proof signed against an earlier predecessor, after that predecessor was redacted.
        _storedPredecessor = _slot - 2;
        _predecessorRedacted = true;
        await _reactor.Added(_signed, _context);
    }

    [Fact] void should_record_no_creator() => CreatorRecorded().ShouldBeNull();
}
