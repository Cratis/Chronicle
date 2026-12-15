// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Projections;
using Cratis.Chronicle.Concepts.Seeding;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Recommendations;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Storage;

namespace Cratis.Chronicle.Setup.for_StorageProviderExtensions;

public class when_a_namespace_scoped_grain_storage_writes_into_a_closing_namespace
{
    [Theory]
    [InlineData(WellKnownGrainStorageProviders.ObserverState)]
    [InlineData(WellKnownGrainStorageProviders.FailedPartitions)]
    [InlineData(WellKnownGrainStorageProviders.Recommendations)]
    [InlineData(WellKnownGrainStorageProviders.ProjectionFutures)]
    [InlineData(WellKnownGrainStorageProviders.ReadModelReplayManager)]
    [InlineData(WellKnownGrainStorageProviders.EventSeeding)]
    [InlineData(WellKnownGrainStorageProviders.Imports)]
    [InlineData(Cratis.Choreography.WellKnownGrainStorageProviders.Jobs)]
    [InlineData(Cratis.Choreography.WellKnownGrainStorageProviders.JobSteps)]
    public async Task should_refuse_before_writing_and_not_retry(string providerName)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var admission = given.closing_namespace_storage.Refuse(store, name);
        await using var services = given.closing_namespace_storage.Build(admission);
        var provider = services.GetRequiredKeyedService<IGrainStorage>(providerName);
        var grain = providerName switch
        {
            WellKnownGrainStorageProviders.ObserverState or WellKnownGrainStorageProviders.FailedPartitions =>
                GrainId.Create(providerName, new ObserverKey("observer", store, name, EventSequenceId.Log).ToString()),
            WellKnownGrainStorageProviders.Recommendations => CompoundGrain(providerName, new RecommendationKey(store, name)),
            WellKnownGrainStorageProviders.ProjectionFutures => GrainId.Create(providerName, new ProjectionFuturesKey("projection", store, name).ToString()),
            WellKnownGrainStorageProviders.ReadModelReplayManager => GrainId.Create(providerName, new ReadModelReplayManagerGrainKey(store, name, "model").ToString()),
            WellKnownGrainStorageProviders.EventSeeding => GrainId.Create(providerName, EventSeedingKey.ForNamespace(store, name).ToString()),
            WellKnownGrainStorageProviders.Imports => GrainId.Create(providerName, new ImportKey(store, name, new ImportId(Guid.NewGuid())).ToString()),
            Cratis.Choreography.WellKnownGrainStorageProviders.Jobs => CompoundGrain(providerName, new JobKey(store, name)),
            _ => CompoundGrain(providerName, new JobStepKey(JobId.New(), store, name))
        };

        var error = await Catch.Exception(() => provider.WriteStateAsync("state", grain, new GrainState<string>()));

        error.ShouldBeOfExactType<NamespaceClosing>();
        await admission.Received(1).Require(store, name);
    }

    static GrainId CompoundGrain(string providerName, string extension) => GrainId.Create(GrainType.Create(providerName), GrainIdKeyExtensions.CreateGuidKey(Guid.NewGuid(), extension));
}
