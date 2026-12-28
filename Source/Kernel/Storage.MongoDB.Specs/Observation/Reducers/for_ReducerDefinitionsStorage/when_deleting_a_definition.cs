// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation.Reducers;
using Cratis.Chronicle.Storage.MongoDB.Sinks;
using MongoDB.Driver;
using KernelReducerDefinition = Cratis.Chronicle.Concepts.Observation.Reducers.ReducerDefinition;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.Reducers.for_ReducerDefinitionsStorage;

[Collection(MongoDBCollection.Name)]
public class when_deleting_a_definition(MongoDBFixture fixture) : Specification
{
    static readonly KernelReducerDefinition _removed = new("old-reducer", EventSequenceId.Log, [], "old-model", true, []);
    static readonly KernelReducerDefinition _other = new("other-reducer", EventSequenceId.Log, [], "other-model", true, []);
    readonly string _databaseName = MongoDBSpecDatabaseNames.New();
    ReducerDefinitionsStorage _storage;
    MongoClient _client;
    bool _hasRemovedDefinition;
    bool _hasRemovedReadModel;
    bool _hasOtherReadModel;
    bool _hasResavedDefinition;
    IEnumerable<ReducerId> _remainingDefinitions;

    async Task Establish()
    {
        _client = new MongoClient(fixture.ConnectionString);
        var database = _client.GetDatabase(_databaseName);
        var eventStoreDatabase = Substitute.For<IEventStoreDatabase>();
        eventStoreDatabase.GetCollection<ReducerDefinition>(Arg.Any<string?>()).Returns(call => database.GetCollection<ReducerDefinition>(call.Arg<string?>()));
        _storage = new ReducerDefinitionsStorage(eventStoreDatabase);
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

    async Task Destroy()
    {
        try
        {
            await _client.DropDatabaseAsync(_databaseName);
        }
        finally
        {
            _client.Dispose();
        }
    }

    [Fact] void should_remove_the_named_definition() => _hasRemovedDefinition.ShouldBeFalse();
    [Fact] void should_no_longer_have_the_removed_reducer_as_a_builder() => _hasRemovedReadModel.ShouldBeFalse();
    [Fact] void should_keep_the_other_reducer_as_a_builder() => _hasOtherReadModel.ShouldBeTrue();
    [Fact] void should_list_only_the_remaining_definition() => _remainingDefinitions.ShouldContainOnly([_other.Identifier]);
    [Fact] void should_allow_the_definition_to_be_saved_again() => _hasResavedDefinition.ShouldBeTrue();
}
