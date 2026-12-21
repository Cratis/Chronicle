// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Bson;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage.when_adding_generations;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class and_the_concurrency_token_cannot_be_decoded(ReplicaSetMongoDBFixture fixture) : given.a_storage_with_stored_generations(fixture)
{
    string _before;
    string _after;
    bool _addedWithDuplicateKeys;
    bool _addedWithInvalidEncoding;

    async Task Establish() => _before = await Fingerprint();

    async Task Because()
    {
        var duplicateKeys = new BsonDocument(allowDuplicateNames: true) { { "1", new BsonDocument() }, { "1", new BsonDocument() } };
        _addedWithDuplicateKeys = await _storage.TryAddGenerations(
            _observed with { ConcurrencyToken = Convert.ToBase64String(duplicateKeys.ToBson()) },
            [Target()]);
        _addedWithInvalidEncoding = await _storage.TryAddGenerations(_observed with { ConcurrencyToken = "not base64!" }, [Target()]);
        _after = await Fingerprint();
    }

    [Fact] void should_reject_a_token_with_duplicate_keys() => _addedWithDuplicateKeys.ShouldBeFalse();
    [Fact] void should_reject_a_token_that_is_not_encoded_bson() => _addedWithInvalidEncoding.ShouldBeFalse();
    [Fact] void should_leave_existing_bytes_unchanged() => _after.ShouldEqual(_before);
}
