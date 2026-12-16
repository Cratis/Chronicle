// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Imports.for_ImportGrainStorageProvider;

public class when_addressing_a_name_with_the_branch_separator : Specification
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_only_open_an_invalid_scope_when_already_listed(bool listed)
    {
        var key = new ImportKey("store", "orders~!", ImportId.New());
        var storage = Substitute.For<IStorage>();
        var store = storage.GetEventStore(key.EventStore);
        store.Namespaces.IsListed(key.Namespace).Returns(listed);
        var provider = new ImportGrainStorageProvider(storage);
        var id = GrainId.Create("chronicle-import", key.ToString());
        var state = new GrainState<ImportGrainState>();

        if (listed)
        {
            await provider.ReadStateAsync("import", id, state);
            await store.GetNamespace(key.Namespace).Imports.Received(1).Get(key.ImportId);
        }
        else
        {
            (await Catch.Exception(() => provider.ReadStateAsync("import", id, state))).ShouldBeOfExactType<InvalidNamespaceName>();
            store.DidNotReceive().GetNamespace(key.Namespace);
        }
    }
}
