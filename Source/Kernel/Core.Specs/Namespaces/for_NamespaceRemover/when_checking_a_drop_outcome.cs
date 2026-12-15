// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_checking_a_drop_outcome : given.a_namespace_remover
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_verify_the_outcome_without_reissuing_the_effect(bool dataRemains)
    {
        var removal = InStage(NamespaceRemovalStage.Drop) with { DataGeneration = 2, StorageName = "tenant~#2" };
        _eventStoreStorage.NamespaceDataRemains(removal).Returns(dataRemains);
        _eventStoreStorage.NamespaceDataRemains(_namespace).Returns(!dataRemains);

        var verified = await _remover.OutcomeReached(_eventStore, removal);

        verified.ShouldEqual(!dataRemains);
        await _eventStoreStorage.DidNotReceive().DropNamespace(_namespace);
        await _namespaceRecords.DidNotReceive().Delete(_namespace);
    }
}
