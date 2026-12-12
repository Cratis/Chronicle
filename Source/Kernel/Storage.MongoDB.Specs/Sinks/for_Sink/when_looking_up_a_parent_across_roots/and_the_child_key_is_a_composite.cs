// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots;

[Collection(MongoDBCollection.Name)]
public class and_the_child_key_is_a_composite(MongoDBFixture fixture) : given.a_real_collection_with_a_composite_child_to_find(fixture)
{
    async Task Because() => await MeasureCompositeLookups();

    [Fact]
    void should_find_the_root_after_scanning_the_collection()
    {
        WriteCompositeMeasurements();
        _sameOrder.Root.ShouldEqual(RootId);
        _sameOrder.Documents.ShouldEqual(DocumentCount);
    }

    [Fact] void should_only_examine_one_document_when_scoped() => _scoped.Documents.ShouldEqual(1);
}
