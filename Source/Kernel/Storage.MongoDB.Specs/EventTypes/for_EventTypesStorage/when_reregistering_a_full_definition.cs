// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventTypes;
using Cratis.Chronicle.Storage.MongoDB.Sinks;

namespace Cratis.Chronicle.Storage.MongoDB.EventTypes.for_EventTypesStorage;

[Collection(MongoDBCollection.Name)]
public class when_reregistering_a_full_definition(MongoDBFixture fixture) : given.a_populated_migration_chain(fixture)
{
    [Theory]
    [InlineData(EventTypeVisibility.Public, EventTypeVisibility.Private, EventTypeVisibility.Private)]
    [InlineData(EventTypeVisibility.Private, EventTypeVisibility.Public, EventTypeVisibility.Public)]
    [InlineData(EventTypeVisibility.Public, EventTypeVisibility.Unspecified, EventTypeVisibility.Public)]
    async Task should_store_caller_metadata_and_keep_visibility_if_unspecified(EventTypeVisibility initial, EventTypeVisibility requested, EventTypeVisibility expected)
    {
        await _storage.Register([new(_chain, EventTypeSource.Code, initial, "previous-store")]);
        var replacement = _chain with { Owner = EventTypeOwner.Server, Tombstone = true };

        await _storage.Register([new(replacement, EventTypeSource.User, requested, "current-store")]);

        var stored = await _storage.GetFor(_chain.Id);
        Metadata(stored).ShouldEqual((EventTypeOwner.Server, EventTypeSource.User, expected, "current-store", true));
    }

    [Fact]
    async Task should_store_the_same_result_for_single_and_one_entry_batch()
    {
        var other = _chain with { Id = "other-migration-chain" };
        await _storage.Register([
            new(_chain, EventTypeSource.User, EventTypeVisibility.Public, "previous-store"),
            new(other, EventTypeSource.User, EventTypeVisibility.Public, "previous-store")
        ]);
        var replacement = _chain with { Owner = EventTypeOwner.Server, Tombstone = true };

        var singleChanged = await _storage.Register(replacement);
        var batchChanged = await _storage.Register([new(replacement with { Id = other.Id }, EventTypeSource.Code)]);

        var single = await _storage.GetFor(_chain.Id);
        var batch = await _storage.GetFor(other.Id);
        singleChanged.ShouldBeTrue();
        batchChanged.ShouldContainOnly(other.Id);
        Metadata(single).ShouldEqual(Metadata(batch));
        Metadata(single).ShouldEqual((EventTypeOwner.Server, EventTypeSource.Code, EventTypeVisibility.Public, string.Empty, true));
        single.Schema.ToJson().ShouldEqual(batch.Schema.ToJson());
    }

    static (EventTypeOwner Owner, EventTypeSource Source, EventTypeVisibility Visibility, string Origin, bool Tombstone) Metadata(EventTypeSchema schema) =>
        (schema.Owner, schema.Source, schema.Visibility, schema.Origin, schema.Type.Tombstone);
}
