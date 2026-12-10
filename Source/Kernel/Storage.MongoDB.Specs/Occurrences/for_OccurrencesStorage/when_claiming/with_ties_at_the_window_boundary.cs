// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_claiming;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class with_ties_at_the_window_boundary(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    Occurrence[] _claimed;

    async Task Establish()
    {
        // The supplementary character sorts after the BMP characters in UTF-8, but before them in UTF-16.
        foreach (var id in new[] { "\uE000", "\uE001", "\uE002", "\uE003", "\U00010000" })
        {
            await _storage.Record(_occurrence with { Id = new(id) });
        }
    }

    async Task Because() => _claimed = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).ToArray();

    [Fact] void should_break_the_tie_by_ordinal_id() => _claimed.Single().Id.Value.ShouldEqual("\U00010000");
}
