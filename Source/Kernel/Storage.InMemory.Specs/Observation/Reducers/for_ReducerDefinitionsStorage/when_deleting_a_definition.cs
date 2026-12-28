// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;

namespace Cratis.Chronicle.Storage.InMemory.Observation.Reducers.for_ReducerDefinitionsStorage;

public class when_deleting_a_definition : Specification
{
    static readonly ReducerDefinition _removed = new("old-reducer", EventSequenceId.Log, [], "old-model", true, []);
    static readonly ReducerDefinition _other = new("other-reducer", EventSequenceId.Log, [], "other-model", true, []);
    readonly ReducerDefinitionsStorage _storage = new();
    bool _hasRemovedDefinition;
    bool _hasRemovedReadModel;
    bool _hasOtherReadModel;
    bool _hasResavedDefinition;
    IEnumerable<ReducerId> _remainingDefinitions;

    async Task Establish()
    {
        await _storage.Save(_removed);
        await _storage.Save(_other);
    }

    async Task Because()
    {
        await _storage.Delete(_removed.Identifier);
        await _storage.Delete(_removed.Identifier);
        _hasRemovedDefinition = await _storage.Has(_removed.Identifier);
        _hasRemovedReadModel = await _storage.HasForReadModel(_removed.ReadModel);
        _hasOtherReadModel = await _storage.HasForReadModel(_other.ReadModel);
        _remainingDefinitions = (await _storage.GetAll()).Select(definition => definition.Identifier).ToArray();

        await _storage.Save(_removed);
        _hasResavedDefinition = await _storage.Has(_removed.Identifier);
    }

    [Fact] void should_remove_the_named_definition() => _hasRemovedDefinition.ShouldBeFalse();
    [Fact] void should_no_longer_have_the_removed_reducer_as_a_builder() => _hasRemovedReadModel.ShouldBeFalse();
    [Fact] void should_keep_the_other_reducer_as_a_builder() => _hasOtherReadModel.ShouldBeTrue();
    [Fact] void should_list_only_the_remaining_definition() => _remainingDefinitions.ShouldContainOnly([_other.Identifier]);
    [Fact] void should_allow_the_definition_to_be_saved_again() => _hasResavedDefinition.ShouldBeTrue();
}
