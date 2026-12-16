// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Security.for_FederationPendingKeyStorage;

public class when_round_tripping_the_federation_pending_key_document : Specification
{
    readonly FederationPendingKeyDocument _document = new("pending-identity", new FederationPendingKeyState("renewal", DateTimeOffset.UnixEpoch, "staging-id", "wrapped-key-marker", "installed", "operation", DateTimeOffset.UnixEpoch.AddMinutes(2)));
    FederationPendingKeyDocument _restored;

    void Because() => _restored = BsonSerializer.Deserialize<FederationPendingKeyDocument>(_document.ToBson());

    [Fact] void should_reload_the_slot_and_protected_key_state() => _restored.ShouldEqual(_document);
}
