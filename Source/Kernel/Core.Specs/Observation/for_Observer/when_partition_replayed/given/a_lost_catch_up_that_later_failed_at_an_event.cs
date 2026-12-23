// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Observation.for_Observer.when_partition_replayed.given;

public class a_lost_catch_up_that_later_failed_at_an_event : a_failure_without_a_position
{
    void Establish()
    {
        _failedPartitionsStorage.State.RegisterAttempt(_partition, EventSequenceNumber.Unavailable, [for_Observer.given.lost_catch_up.StoredText], string.Empty);
        _failedPartitionsStorage.State.RegisterAttempt(_partition, 12UL, ["The replay failed"], string.Empty);
        GivenFailedEventAt(_partition, 12UL, _replayedType);
    }
}
