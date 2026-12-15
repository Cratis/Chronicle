// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_verifying_the_drop_and_a_raced_grain_flushes_before_the_inventory : given.a_namespace_remover
{
    bool _flushed;
    NamespaceRemovalStageOutcome _outcome;

    void Establish()
    {
        // The grain activated, wrote and deactivated before the inventory, which therefore finds nothing left.
        _grainDeactivation.TryDrain(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(_ =>
        {
            _flushed = true;
            return true;
        });
        _eventStoreStorage.NamespaceDataRemains(Arg.Is<NamespaceLifecycle>(state => state.StorageName == "pinned~#1")).Returns(_ => _flushed);
        _cacheRelease.TryForgetEverywhere(_eventStore, _namespace, Arg.Any<TimeSpan>()).Returns(true);
    }

    async Task Because() => _outcome = await _remover.ExecuteForIncarnation(_eventStore, InStage(NamespaceRemovalStage.VerifyDropped) with { StorageName = "pinned~#1" });

    [Fact] void should_send_removal_back_to_deactivating_and_dropping() => _outcome.ShouldEqual(NamespaceRemovalStageOutcome.RequiresDeactivation);
}
