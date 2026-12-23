// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.Sql.Sinks;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_appending_a_large_postgresql_batch;

[Collection(PostgreSqlCollection.Name)]
public class and_the_identities_are_looked_up(PostgreSqlFixture fixture) : given.a_postgresql_event_batch(fixture)
{
    static readonly EventPublication _single = new("payment-single", "intent-single");
    IReadOnlyDictionary<string, StoredEventPublication> _publications;

    async Task Because()
    {
        (await Storage.AppendManyWithIdentities(Batch)).IsSuccess.ShouldBeTrue();
        (await Storage.AppendPublication(_single, Event(101))).IsSuccess.ShouldBeTrue();
        _publications = await Storage.TryGetPublications(Batch.Select(_ => _.Identity!.Id).Append(_single.Id));
    }

    [Fact] void should_return_the_slot_of_every_event_in_the_batch() => Batch.Where(_ => _publications[_.Identity!.Id].SequenceNumber != _.SequenceNumber).ShouldBeEmpty();
    [Fact] void should_return_the_slot_of_the_single_publication() => _publications[_single.Id].SequenceNumber.Value.ShouldEqual(101UL);
}
