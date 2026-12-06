// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_using_an_alias_of_a_well_known_sequence;

public class and_deactivating : given.an_event_sequence_aliasing_a_well_known_sequence
{
    Exception _error;

    async Task Because() => _error = await Catch.Exception(() => _eventSequence.OnDeactivateAsync(
        new DeactivationReason(DeactivationReasonCode.None, string.Empty),
        CancellationToken.None));

    [Fact] void should_complete() => _error.ShouldBeNull();
    [Fact] void should_not_write_state() => StateWrites.ShouldEqual(0);
}
