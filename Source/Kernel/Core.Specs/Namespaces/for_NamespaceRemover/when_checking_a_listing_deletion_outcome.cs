// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Namespaces.for_NamespaceRemover;

public class when_checking_a_listing_deletion_outcome : given.a_namespace_remover
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task should_verify_the_outcome_without_reissuing_the_effect(bool isListed)
    {
        _namespaceRecords.IsListed(_namespace).Returns(isListed);

        var verified = await _remover.OutcomeReached(_eventStore, InStage(NamespaceRemovalStage.DeleteListing));

        verified.ShouldEqual(!isListed);
        await _eventStoreStorage.DidNotReceive().DropNamespace(_namespace);
        await _namespaceRecords.DidNotReceive().Delete(_namespace);
    }
}
