// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_Sink.when_looking_up_a_parent_across_roots;

[Collection(MongoDBCollection.Name)]
public class and_no_index_covers_the_path(MongoDBFixture fixture) : given.a_real_collection_of_roots_with_children(fixture)
{
    LookupMeasurements _measurements;

    async Task Because() => _measurements = await MeasureLookups();

    [Fact]
    void should_not_find_a_root_for_a_missing_parent()
    {
        WriteMeasurements(_measurements);
        _measurements.Miss.Root.ShouldBeNull();
    }

    [Fact] void should_find_the_legacy_root_holding_a_scalar_at_an_object_typed_path() => _measurements.Legacy.Root.ShouldEqual("root-legacy");
    [Fact] void should_examine_every_root_for_a_miss() => _measurements.Miss.Documents.ShouldEqual(DocumentCount);
    [Fact] void should_find_one_of_the_shared_roots() => new[] { "root-shared-1", "root-shared-2" }.ShouldContain(_measurements.Shared.Root);
}
