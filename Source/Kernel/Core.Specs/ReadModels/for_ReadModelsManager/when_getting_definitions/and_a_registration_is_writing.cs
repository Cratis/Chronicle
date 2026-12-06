// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_getting_definitions;

public class and_a_registration_is_writing : given.a_read_models_manager_with_controlled_storage
{
    TaskCompletionSource _write;
    Task _registration;
    ReadModelDefinition _added;
    IEnumerable<ReadModelDefinition> _whileWriting;
    IEnumerable<ReadModelDefinition> _afterWriting;

    void Establish()
    {
        _added = for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("added", "Added");
        _write = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _storage.WriteStateAsync().Returns(_write.Task);
    }

    async Task Because()
    {
        _registration = _manager.Register([_stored, _added]);
        _whileWriting = await _manager.GetDefinitions();
        _write.SetResult();
        await _registration;
        _afterWriting = await _manager.GetDefinitions();
    }

    [Fact] void should_return_the_stored_definitions_while_writing() => _whileWriting.Select(_ => _.Identifier).ShouldContainOnly([_stored.Identifier]);
    [Fact] void should_return_the_written_definitions_once_written() => _afterWriting.Select(_ => _.Identifier).ShouldContainOnly([_stored.Identifier, _added.Identifier]);
}
