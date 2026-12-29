// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Choreography.Jobs;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_the_last_concluded_replay_job : Specification
{
    readonly JobId _job = JobId.New();
    KernelObserverState _restored;
    KernelObserverState _legacy;

    void Because()
    {
        var document = new KernelObserverState { Identifier = "observer", LastConcludedReplayJob = _job }.ToMongoDB().ToBsonDocument();
        _restored = BsonSerializer.Deserialize<ObserverState>(document).ToKernel();
        document.Remove(BsonClassMap.LookupClassMap(typeof(ObserverState)).GetMemberMap(nameof(ObserverState.LastConcludedReplayJob)).ElementName);
        _legacy = BsonSerializer.Deserialize<ObserverState>(document).ToKernel();
    }

    [Fact] void should_restore_the_concluded_replay_job() => _restored.LastConcludedReplayJob.ShouldEqual(_job);
    [Fact] void should_load_a_document_that_did_not_record_the_job() => _legacy.LastConcludedReplayJob.ShouldBeNull();
}
