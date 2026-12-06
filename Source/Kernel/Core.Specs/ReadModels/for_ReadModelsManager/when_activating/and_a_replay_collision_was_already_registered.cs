// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Diagnostics;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Projections;
using Cratis.Chronicle.Projections.Engine.Pipelines;
using Cratis.Chronicle.Storage;
using Cratis.Chronicle.Storage.ReadModels;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging;
using Orleans.TestKit;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_activating;

public class and_a_replay_collision_was_already_registered : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_warn_once_for_the_pair_without_an_extra_storage_read(bool register)
    {
        var silo = new TestKitSilo();
        var logger = new StructuredWarningCapture<ReadModelsManager>();
        silo.AddService<ILogger<ReadModelsManager>>(logger);
        silo.AddService(Substitute.For<IProjectionPipelineManager>());
        var storage = Substitute.For<IStorage>();
        var eventStore = Substitute.For<IEventStoreStorage>();
        var storedDefinitions = Substitute.For<IReadModelDefinitionsStorage>();
        storage.GetEventStore("application").Returns(eventStore);
        eventStore.ReadModels.Returns(storedDefinitions);
        silo.AddService(storage);
        silo.AddService(Substitute.For<IReadModelSinkProvenance>());
        silo.AddService<ISinkConfigurations>(DefaultSinkConfigurations.Instance);
        silo.AddService(Substitute.For<ISinkChangeReplays>());
        silo.AddProbe(_ => Substitute.For<IReadModel>());
        var projections = Substitute.For<IProjectionsManager>();
        projections.GetProjectionDefinitions().Returns([]);
        silo.AddProbe(_ => projections);
        var namespaces = Substitute.For<INamespaces>();
        namespaces.GetAll().Returns([]);
        silo.AddProbe(_ => namespaces);
        var manager = await silo.CreateGrainAsync<ReadModelsManager>("application");
        var orders = given.a_read_models_manager.DefinitionFor("orders", "Orders");
        var victim = given.a_read_models_manager.DefinitionFor("victim", "Victim") with { ContainerName = "replay-orders" };
        silo.StorageManager.GetStorage<ReadModelsManagerState>(typeof(ReadModelsManager).FullName).State.ReadModels = [orders, victim];

        if (register) await manager.Register([orders, victim]);
        else await manager.OnActivateAsync(CancellationToken.None);

        logger.Warnings.Count.ShouldEqual(1);
        logger.Warnings[0].Fields["EventStore"].ShouldEqual("application");
        logger.Warnings[0].Fields["Collection"].ShouldEqual("replay-orders");
        await storedDefinitions.DidNotReceive().GetAll();
        if (register) return; // Registration's own provenance reads are covered by the registration specs.
        storage.ReceivedCalls().ShouldBeEmpty();
        storedDefinitions.ReceivedCalls().ShouldBeEmpty();
    }
}
