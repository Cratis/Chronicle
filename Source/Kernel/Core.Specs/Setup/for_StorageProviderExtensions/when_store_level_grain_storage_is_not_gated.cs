// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Concepts.Observation;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Storage;

namespace Cratis.Chronicle.Setup.for_StorageProviderExtensions;

public class when_store_level_grain_storage_is_not_gated
{
    [Theory]
    [InlineData(WellKnownGrainStorageProviders.ObserverDefinitions)]
    [InlineData(WellKnownGrainStorageProviders.EventSequences)]
    public async Task should_not_check_core_admission(string providerName)
    {
        EventStoreName store = "store";
        EventStoreNamespaceName name = "tenant";
        var admission = given.closing_namespace_storage.Refuse(store, name);
        await using var services = given.closing_namespace_storage.Build(admission);
        var provider = services.GetRequiredKeyedService<IGrainStorage>(providerName);
        var key = string.Equals(providerName, WellKnownGrainStorageProviders.ObserverDefinitions, StringComparison.Ordinal)
            ? new ObserverKey("observer", store, name, EventSequenceId.Log).ToString()
            : new EventSequenceKey(EventSequenceId.Log, store, name).ToString();

        await provider.ClearStateAsync("state", GrainId.Create(providerName, key), new GrainState<string>());

        await admission.DidNotReceive().Require(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>());
    }
}
