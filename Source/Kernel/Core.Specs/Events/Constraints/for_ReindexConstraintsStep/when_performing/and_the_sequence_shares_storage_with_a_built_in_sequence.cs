// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Events.Constraints.for_ReindexConstraintsStep.when_performing;

public class and_the_sequence_shares_storage_with_a_built_in_sequence : for_ReindexConstraintsStep.given.a_handoff_reindex_step
{
    void Establish()
    {
        _state.EventSequenceId = "systém";
        _reservedIds.WellKnownDestinationOf(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<EventSequenceId>())
            .Returns(Task.FromResult<EventSequenceId?>(EventSequenceId.System));
    }

    async Task Because() => await Perform();

    bool ReservedEventSequenceNameOf() => _result.TryGetException(out var error) && error is ReservedEventSequenceName;

    [Fact] void should_fail_with_the_refusal() => _result.TryGetException(out var error).ShouldBeTrue();
    [Fact] void should_name_the_refusal() => ReservedEventSequenceNameOf().ShouldBeTrue();
    [Fact] async Task should_not_start_a_rebuild() => await _sequence.DidNotReceive().ConstraintIndexRebuildStarting(Arg.Any<ConstraintIndexRebuildRunId>(), Arg.Any<IEnumerable<ConstraintName>>());
    [Fact] async Task should_not_clear() => await _uniqueStorage.DidNotReceive().ClearValues(Arg.Any<UniqueConstraintDefinition>(), Arg.Any<string>());
}
