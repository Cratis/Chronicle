// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Sequences.given;
using Cratis.Chronicle.Storage.Compliance;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Storage.MongoDB.EventSequences.for_EventSequenceStorage;

[PerFactSpecificationLifecycle]
[Collection(ReplicaSetMongoDBCollection.Name)]
public class when_protecting_revision_history(ReplicaSetMongoDBFixture fixture) : history_privacy_contract
{
    readonly MongoEventSequenceWindowHarness _harness = new() { Fixture = fixture };

    protected override async Task<(IEventSequenceStorage Sequence, IEncryptionKeyStorage Keys)> CreateStorage(IEventTypesStorage eventTypes) =>
        (await _harness.CreateStorage(_store, _namespace, eventTypes), _harness.CreateKeyStorage());

    void Destroy() => _harness.Dispose();
}
