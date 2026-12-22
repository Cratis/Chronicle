// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_webhook_retirement : Specification
{
    static readonly WebhookRetirement _retirement = new("https://receiver.example", DateTimeOffset.UnixEpoch);
    KernelObserverState _restored;
    KernelObserverState _legacy;

    void Because()
    {
        var document = new KernelObserverState { Identifier = "observer", WebhookRetirement = _retirement }.ToMongoDB().ToBsonDocument();
        _restored = BsonSerializer.Deserialize<ObserverState>(document).ToKernel();
        document.Remove(BsonClassMap.LookupClassMap(typeof(ObserverState)).GetMemberMap(nameof(ObserverState.WebhookRetirement)).ElementName);
        _legacy = BsonSerializer.Deserialize<ObserverState>(document).ToKernel();
    }

    [Fact] void should_keep_the_incident_evidence_on_reload() => _restored.WebhookRetirement.ShouldEqual(_retirement);
    [Fact] void should_load_a_document_from_before_the_record_existed() => _legacy.WebhookRetirement.ShouldBeNull();
}
