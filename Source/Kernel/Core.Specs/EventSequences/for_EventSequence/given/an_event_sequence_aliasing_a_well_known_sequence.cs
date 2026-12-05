// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.given;

/// <summary>
/// An event sequence whose identifier is not a built-in one, but which the storage provider resolves to the system sequence.
/// </summary>
public class an_event_sequence_aliasing_a_well_known_sequence : an_event_sequence
{
    protected override EventSequenceId SequenceId => "systém";
    protected virtual EventSequenceMutationEpoch InitialMutationEpoch => EventSequenceMutationEpoch.Initial;

    protected override void ConfigureSequenceName()
    {
        _reservedEventSequenceIds
            .WellKnownDestinationOf(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>())
            .Returns(Task.FromResult<EventSequenceId?>(EventSequenceId.System));
        _stateStorage.State.MutationEpoch = InitialMutationEpoch;
    }
}
