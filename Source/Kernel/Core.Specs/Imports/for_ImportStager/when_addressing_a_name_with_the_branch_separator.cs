// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Imports;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Namespaces;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Imports.for_ImportStager;

public class when_addressing_a_name_with_the_branch_separator : Specification
{
    [Fact]
    public async Task should_refuse_an_unlisted_invalid_scope_before_opening_its_storage()
    {
        var key = new ImportKey("store", "orders~!", ImportId.New());
        var storage = Substitute.For<IStorage>();
        var store = storage.GetEventStore(key.EventStore);
        store.Namespaces.IsListed(key.Namespace).Returns(false);
        var stager = new ImportStager(Substitute.For<IGrainFactory>(), storage, Options.Create(new ChronicleOptions()));

        (await Catch.Exception(() => stager.Stage(key, 0, 0, [], []))).ShouldBeOfExactType<InvalidNamespaceName>();
        store.DidNotReceive().GetNamespace(key.Namespace);
    }
}
