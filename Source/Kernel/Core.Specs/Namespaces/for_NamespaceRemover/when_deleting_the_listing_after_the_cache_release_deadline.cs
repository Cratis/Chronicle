// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_deleting_the_listing_after_the_cache_release_deadline : given.a_namespace_remover
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_cap_grain_release_and_cache_sweep_only_after_the_bypass(bool bypassed)
    {
        var state = InStage(NamespaceRemovalStage.DeleteListing) with { LastFailure = bypassed ? "NamespaceCachesNotForgotten" : string.Empty };
        var bestEffortBudget = TimeSpan.FromSeconds(2);

        await _remover.ExecuteForIncarnation(_eventStore, state);

        await _namespaceRecords.Received(1).Delete(_namespace);
        await _grainDeactivation.Received(1).RequestDeactivationOf(_eventStore, _namespace, Arg.Is<TimeSpan>(budget => (budget <= bestEffortBudget) == bypassed));
        await _cacheRelease.Received(1).TryForgetEverywhere(_eventStore, _namespace, Arg.Is<TimeSpan>(budget => (budget <= bestEffortBudget) == bypassed));
    }
}
