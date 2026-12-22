// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Choreography.Jobs;
using Cratis.Choreography.Storage;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Sinks;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_EventStoreNamespaceStorage;

public class when_listing_sequences_with_secondary_reads_configured : Specification
{
    EventStoreNamespaceStorage _storage;
    IEnumerable<EventSequenceId> _listed;

    void Establish()
    {
        var database = Substitute.For<IEventStoreNamespaceDatabase>();
        var secondary = Substitute.For<IMongoCollection<EventSequenceState>>();
        var primary = Substitute.For<IMongoCollection<EventSequenceState>>();
        database.GetCollection<EventSequenceState>(WellKnownCollectionNames.EventSequences).Returns(secondary);
        secondary.WithReadPreference(ReadPreference.Primary).Returns(primary);
        SetListedSequences(secondary, []);
        SetListedSequences(primary, ["orders"]);
        _storage = new(
            "store",
            "namespace",
            database,
            Substitute.For<IEventTypesStorage>(),
            Substitute.For<Json.IExpandoObjectConverter>(),
            new JsonSerializerOptions(),
            Substitute.For<ISinks>(),
            new InMemoryJobsStorage(Substitute.For<IJobTypes>()),
            Options.Create(new ChronicleOptions()),
            NullLoggerFactory.Instance);
    }

    async Task Because() => _listed = await _storage.GetEventSequences();

    [Fact] void should_list_the_registration_visible_on_the_primary() => _listed.ShouldEqual([(EventSequenceId)"orders"]);

    static void SetListedSequences(IMongoCollection<EventSequenceState> collection, string[] ids)
    {
        var cursor = Substitute.For<IAsyncCursor<string>>();
        cursor.MoveNextAsync(default).Returns(true, false);
        cursor.Current.Returns(ids);
        collection.DistinctAsync<string>("_id", FilterDefinition<EventSequenceState>.Empty).ReturnsForAnyArgs(cursor);
    }
}
