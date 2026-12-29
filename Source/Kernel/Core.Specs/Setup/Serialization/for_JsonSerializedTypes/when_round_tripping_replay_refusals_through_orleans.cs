// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Observation;
using Cratis.Chronicle.Recommendations;
using Microsoft.Extensions.DependencyInjection;
using Orleans.Serialization;

namespace Cratis.Chronicle.Setup.Serialization.for_JsonSerializedTypes;

public class when_round_tripping_replay_refusals_through_orleans : Specification
{
    const string Reason = "The replay was not started.";
    Exception _notPerformed;
    Exception _globalProjection;
    Exception _generationInitialization;

    void Because()
    {
        var services = new ServiceCollection();
        services.AddExceptionSerialization();
        services.AddSerializer(builder => builder.AddJsonSerializer(JsonSerializedTypes.Includes, new JsonSerializerOptions()));
        var serializer = services.BuildServiceProvider().GetRequiredService<Serializer>();
        _notPerformed = RoundTrip(serializer, new RecommendationNotPerformed(Reason));
        _globalProjection = RoundTrip(serializer, new GlobalProjectionReplayNotSupported());
        _generationInitialization = RoundTrip(serializer, new GenerationInitializationReplayNotSupported(Reason));
    }

    [Fact] void should_keep_the_type_of_a_recommendation_that_was_not_performed() => _notPerformed.ShouldBeOfExactType<RecommendationNotPerformed>();
    [Fact] void should_keep_the_reason_of_a_recommendation_that_was_not_performed() => _notPerformed.Message.ShouldEqual(Reason);
    [Fact] void should_keep_the_type_of_a_refused_global_projection_replay() => _globalProjection.ShouldBeOfExactType<GlobalProjectionReplayNotSupported>();
    [Fact] void should_keep_the_type_of_a_replay_refused_during_generation_initialization() => _generationInitialization.ShouldBeOfExactType<GenerationInitializationReplayNotSupported>();

    static Exception RoundTrip(Serializer serializer, Exception original)
    {
        // A thrown exception carries a TargetSite, which System.Text.Json cannot write.
        var thrown = Catch.Exception((Action)(() => throw original));
        return serializer.Deserialize<Exception>(serializer.SerializeToArray(thrown))!;
    }
}
