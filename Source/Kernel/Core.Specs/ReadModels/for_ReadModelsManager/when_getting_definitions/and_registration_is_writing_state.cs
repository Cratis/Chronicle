// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Storage.Sinks;
using Orleans.Core;
using Orleans.TestKit;
using KernelStorage = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_getting_definitions;

public class and_registration_is_writing_state : Specification
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_only_return_committed_definitions(bool writeSucceeds)
    {
        var committed = for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("committed", "Committed");
        var incoming = for_ReadModelsManager.given.a_read_models_manager.DefinitionFor("incoming", "Incoming");
        var silo = new TestKitSilo();
        var storage = Substitute.For<IStorage<ReadModelsManagerState>>();
        storage.State = new ReadModelsManagerState { ReadModels = [committed] };
        silo.Options.StorageFactory = _ => storage;
        silo.AddService(Substitute.For<IProjectionPipelineManager>());
        silo.AddService(Substitute.For<KernelStorage>());
        silo.AddService(Substitute.For<IReadModelSinkProvenance>());
        silo.AddService<ISinkConfigurations>(DefaultSinkConfigurations.Instance);
        silo.AddProbe(_ => Substitute.For<IReadModel>());
        var manager = await silo.CreateGrainAsync<ReadModelsManager>("store");
        var writeStarted = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writeCompletion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var writeError = new IOException("Write failed");
        var deadline = TimeSpan.FromSeconds(5);
        storage.WriteStateAsync().Returns(_ =>
        {
            writeStarted.SetResult();
            return writeCompletion.Task;
        });

        var registration = manager.Register([incoming]);
        try
        {
            await writeStarted.Task.WaitAsync(deadline, TimeProvider.System);
            (await manager.GetDefinitions().WaitAsync(deadline, TimeProvider.System)).ShouldContainOnly(committed);
        }
        finally
        {
            if (writeSucceeds) writeCompletion.SetResult();
            else writeCompletion.SetException(writeError);
        }

        if (writeSucceeds)
        {
            await registration.WaitAsync(deadline, TimeProvider.System);
            (await manager.GetDefinitions()).ShouldContainOnly(committed, incoming);
        }
        else
        {
            (await Catch.Exception(() => registration.WaitAsync(deadline, TimeProvider.System))).ShouldEqual(writeError);
            (await manager.GetDefinitions()).ShouldContainOnly(committed);
        }
    }
}
