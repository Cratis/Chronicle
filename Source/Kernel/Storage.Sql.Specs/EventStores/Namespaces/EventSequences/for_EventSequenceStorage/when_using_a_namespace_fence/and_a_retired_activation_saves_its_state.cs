// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_using_a_namespace_fence;

/// <summary>
/// The namespace is open as one incarnation while an activation loaded in an earlier one still holds a snapshot.
/// </summary>
public class and_a_retired_activation_saves_its_state : given.a_fenced_storage
{
    Exception _error;
    Chronicle.Storage.EventSequences.EventSequenceState _state;

    async Task Establish() => await _fenced.SaveState(_context, new() { SequenceNumber = 5 });

    async Task Because()
    {
        var retired = NamespaceIncarnationId.New();
        _error = await Catch.Exception(() => _fenced.SaveState(new(retired, CancellationToken.None) { ActivationIncarnation = retired }, new() { SequenceNumber = 99 }));
        _state = await _storage.GetState();
    }

    [Fact] void should_refuse_the_retired_snapshot() => _error.ShouldBeOfExactType<NamespaceCommitRejected>();
    [Fact] void should_keep_the_state_of_the_open_incarnation() => _state.SequenceNumber.Value.ShouldEqual(5UL);
}
