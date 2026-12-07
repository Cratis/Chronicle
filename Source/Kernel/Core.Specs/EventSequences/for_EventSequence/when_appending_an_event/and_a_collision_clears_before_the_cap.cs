// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

public class and_a_collision_clears_before_the_cap : given.a_single_append_retry
{
    void Establish() => _storageCollisions = EventSequence.MaxSequenceNumberCollisionAttempts - 1;
    async Task Because() => _result = await AppendWithScope();

    [Fact] void should_append_the_event() => _result.IsSuccess.ShouldBeTrue();
    [Fact] void should_report_the_renumbered_position() => _result.SequenceNumber.ShouldEqual((EventSequenceNumber)(5UL + (ulong)_storageCollisions));
}
