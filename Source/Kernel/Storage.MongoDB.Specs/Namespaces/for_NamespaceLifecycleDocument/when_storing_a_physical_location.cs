// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Namespaces;

namespace Cratis.Chronicle.Storage.MongoDB.Namespaces.for_NamespaceLifecycleDocument;

public class when_storing_a_physical_location : Specification
{
    [Theory]
    [InlineData(null, 0)]
    [InlineData(null, 2)]
    [InlineData("Tenant~#2", 2)]
    [InlineData("Tenant~#2~qa", 0)]
    public void should_only_store_non_default_fields_and_read_the_same_location(string? storageName, long generation)
    {
        var lifecycle = NamespaceLifecycle.Open("Tenant", NamespaceIncarnationId.New(), DateTimeOffset.UnixEpoch) with
        {
            StorageName = storageName,
            DataGeneration = generation
        };

        var document = NamespaceLifecycleDocument.Encode(lifecycle);

        document.Contains("storageName").ShouldEqual(storageName is not null);
        document.Contains("dataGeneration").ShouldEqual(generation != 0);
        NamespaceLifecycleDocument.Decode(document).ShouldEqual(lifecycle);
    }
}
