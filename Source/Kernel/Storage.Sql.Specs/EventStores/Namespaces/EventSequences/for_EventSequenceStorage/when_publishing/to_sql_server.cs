// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_publishing;

[Collection(SqlServerCollection.Name)]
public class to_sql_server(SqlServerFixture fixture) : Specification
{
    string _connectionString;
    given.EventSequenceStorageHost _host;
    EventSequenceStorage _storage;
    IReadOnlyDictionary<string, StoredEventPublication> _publications;

    async Task Establish()
    {
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _connectionString = await fixture.CreateDatabase();
        _host = given.EventSequenceStorageHost.ForSqlServer(_connectionString, identities, Substitute.For<IEventTypesStorage>());
        _storage = (EventSequenceStorage)_host.Open();
    }

    async Task Because()
    {
        (await _storage.AppendPublication(new("single", "single-intent"), EventAt(0))).IsSuccess.ShouldBeTrue();
        (await _storage.AppendManyWithIdentities([
            EventAt(1) with { Identity = new("first", "first-intent") },
            EventAt(2),
            EventAt(3) with { Identity = new("last", "last-intent") }])).IsSuccess.ShouldBeTrue();
        _publications = await _storage.TryGetPublications(["single", "first", "last", "never-stored"]);
    }

    async Task Destroy()
    {
        _host?.Dispose();
        if (_connectionString is not null) await fixture.QueueDatabaseDrop(_connectionString);
    }

    [Fact] void should_only_return_the_stored_identities() => _publications.Count.ShouldEqual(3);
    [Fact] void should_return_the_slot_of_the_single_publication() => _publications["single"].SequenceNumber.Value.ShouldEqual(0UL);
    [Fact] void should_return_the_slot_of_the_first_event_in_the_batch() => _publications["first"].SequenceNumber.Value.ShouldEqual(1UL);
    [Fact] void should_return_the_slot_of_the_last_event_in_the_batch() => _publications["last"].SequenceNumber.Value.ShouldEqual(3UL);

    static EventToAppendToStorage EventAt(ulong number) => new(
        number,
        EventSourceType.Default,
        "order-1",
        EventStreamType.All,
        EventStreamId.Default,
        new EventType("order-placed", 1),
        CorrelationId.New(),
        [],
        [],
        [],
        DateTimeOffset.UtcNow,
        new ExpandoObject(),
        "content-hash");
}
