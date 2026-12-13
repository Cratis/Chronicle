// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json.Nodes;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences.Concurrency;
using Cratis.Chronicle.Concepts.Identities;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_an_event;

/// <summary>
/// An event merged out of a branch arrives with the causation it had there, which names the branch. Appended to
/// production, it is production's event and belongs to no branch.
/// </summary>
public class and_the_causation_claims_a_branch : given.an_event_sequence
{
    static readonly Causation _cause = new(DateTimeOffset.UnixEpoch, CausationType.Root, new Dictionary<string, string>());

    Task Because() => _eventSequence.Append(
        EventSourceType.Default,
        _eventSourceId,
        EventStreamType.All,
        EventStreamId.Default,
        _eventType,
        new JsonObject(),
        CorrelationId.New(),
        [_cause, BranchProvenance.ForAppend(new("Simulation", "run-1"), DateTimeOffset.UnixEpoch)],
        Identity.System,
        [],
        ConcurrencyScope.None);

    [Fact] void should_record_no_branch() => BranchProvenance.AppendedIn(_appendedCausation).ShouldBeNull();
    [Fact] void should_keep_the_rest_of_the_causation() => _appendedCausation.ShouldContainOnly(_cause);
}
