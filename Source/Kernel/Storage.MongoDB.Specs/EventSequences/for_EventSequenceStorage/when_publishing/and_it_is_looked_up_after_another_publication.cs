// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_publishing;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_it_is_looked_up_after_another_publication(ReplicaSetMongoDBFixture fixture) : a_publication(fixture)
{
    IReadOnlyDictionary<string, StoredEventPublication> _publications;

    async Task Establish() => (await _storage.AppendPublication(_publication with { Id = "other" }, PublicationEvent(0))).IsSuccess.ShouldBeTrue();

    async Task Because()
    {
        (await _storage.AppendPublication(_publication, PublicationEvent(1))).IsSuccess.ShouldBeTrue();
        _publications = await _storage.TryGetPublications([_publication.Id, "other", "never-stored"]);
    }

    [Fact] void should_only_return_the_stored_publications() => _publications.Keys.Order(StringComparer.Ordinal).ShouldEqual([_publication.Id, "other"]);
    [Fact] void should_return_the_slot_it_was_stored_in() => _publications[_publication.Id].SequenceNumber.Value.ShouldEqual(1UL);
    [Fact] void should_return_the_slot_of_the_other_publication() => _publications["other"].SequenceNumber.Value.ShouldEqual(0UL);
}
