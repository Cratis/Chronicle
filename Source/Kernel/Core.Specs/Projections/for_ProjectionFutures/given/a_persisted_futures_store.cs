// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Keys;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Properties;
using Cratis.Chronicle.Releases;
using Orleans.Core;
using Orleans.TestKit;
using KernelStorage = Cratis.Chronicle.Storage.IStorage;

namespace Cratis.Chronicle.Projections.for_ProjectionFutures.given;

public class a_persisted_futures_store : Specification
{
    protected FuturesTelemetry _telemetry;
    protected ProjectionFutures _grain;
    protected IStorage<ProjectionFuturesState> _storage;

    async Task Establish()
    {
        _telemetry = new();
        (_grain, _storage) = await CreateStore(_telemetry, FuturesTelemetry.Key);
    }

    void Destroy() => _telemetry.Dispose();

    internal static async Task<(ProjectionFutures Grain, IStorage<ProjectionFuturesState> Storage)> CreateStore(
        FuturesTelemetry telemetry,
        ProjectionFuturesKey key,
        KernelStorage? kernelStorage = null,
        IClusterReleases? releases = null)
    {
        var storage = Substitute.For<IStorage<ProjectionFuturesState>>();
        storage.State = new ProjectionFuturesState();
        var silo = new TestKitSilo();
        silo.Options.StorageFactory = _ => storage;
        silo.AddService(telemetry.Metrics);
        if (kernelStorage is not null)
        {
            silo.AddService(kernelStorage);
        }

        if (releases is not null)
        {
            silo.AddService(releases);
        }

        var grain = await silo.CreateGrainAsync<ProjectionFutures>(key.ToString());
        return (grain, storage);
    }

    internal static ProjectionFuture Future(EventSequenceNumber sequenceNumber, double age) => new(
        ProjectionFutureId.New(),
        FuturesTelemetry.Key.ProjectionId,
        AppendedEvent.EmptyWithEventTypeAndEventSequenceNumber(new EventType("child", 1), sequenceNumber),
        PropertyPath.Root,
        new PropertyPath("children"),
        new PropertyPath("id"),
        new PropertyPath("id"),
        new Key("parent", ArrayIndexers.NoIndexers),
        FuturesTelemetry.Now.AddSeconds(-age));
}
