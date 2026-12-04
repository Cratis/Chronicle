// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.Replaying;
using Cratis.Chronicle.Observation.States;
using MongoDB.Bson;
using MongoDB.Bson.IO;
using MongoDB.Bson.Serialization;

namespace Cratis.Chronicle.Storage.MongoDB.Recommendations.for_RecommendationStateSerializer;

public class when_reading_stored_replay_candidate_reasons : Specification
{
    public static TheoryData<Type> ReasonTypes() =>
        [.. typeof(ReplayCandidateReason).Assembly.GetTypes().Where(type => type.IsSubclassOf(typeof(ReplayCandidateReason)))];

    [Theory]
    [MemberData(nameof(ReasonTypes))]
    public void should_restore_each_concrete_reason_and_preserve_its_discriminator(Type reasonType)
    {
        var serializer = new RecommendationStateSerializer();
        BsonClassMap.IsClassMapRegistered(reasonType).ShouldBeTrue();

        using var reader = new BsonDocumentReader(StoredRecommendation(reasonType));
        var restored = serializer.Deserialize(BsonDeserializationContext.CreateRoot(reader), default);
        restored.Request.ShouldBeOfExactType<ReplayCandidateRequest>();
        ((ReplayCandidateRequest)restored.Request).Reasons.Single().GetType().ShouldEqual(reasonType);

        var written = new BsonDocument();
        using var writer = new BsonDocumentWriter(written);
        serializer.Serialize(BsonSerializationContext.CreateRoot(writer), default, restored);
        written["request"]["reasons"].AsBsonArray.Single()["_t"].AsString.ShouldEqual(reasonType.Name);
    }

    static BsonDocument StoredRecommendation(Type reasonType) => new()
    {
        { "type", typeof(IReplayCandidateRecommendation).AssemblyQualifiedName! },
        { "request", new BsonDocument("reasons", new BsonArray { StoredReason(reasonType) }) }
    };

    static BsonDocument StoredReason(Type reasonType)
    {
        var reason = new BsonDocument
        {
            { "_t", reasonType.Name },
            { "type", reasonType.Name.Replace(nameof(ReplayCandidateReason), string.Empty, StringComparison.Ordinal) }
        };
        if (reasonType == typeof(EventTypesChangedReplayCandidateReason))
        {
            reason
                .Add("currentEventTypes", new BsonArray())
                .Add("newEventTypes", new BsonArray());
        }
        return reason;
    }
}
