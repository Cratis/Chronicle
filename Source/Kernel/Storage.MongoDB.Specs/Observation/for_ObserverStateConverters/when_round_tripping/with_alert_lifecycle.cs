// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;
using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_round_tripping;

public class with_alert_lifecycle : Specification
{
    KernelObserverState _original;
    KernelObserverState _ordinary;

    void Establish() => _original = new()
    {
        Identifier = "observer",
        AlertLifecycleId = Guid.NewGuid(),
        AlertRevision = 42,
        AlertDisposition = AlertDisposition.Retired,
        QuarantineEpisodeId = Guid.NewGuid(),
        QuarantineReason = ObserverQuarantineReason.CursorAheadOfTail,
        QuarantineReasonEpisodeId = Guid.NewGuid()
    };

    void Because()
    {
        var bson = _original.ToMongoDB().ToBson();
        _ordinary = BsonSerializer.Deserialize<ObserverState>(bson).ToKernel();
    }

    [Fact] void should_round_trip_the_lifecycle() => _ordinary.AlertLifecycleId.ShouldEqual(_original.AlertLifecycleId);
    [Fact] void should_round_trip_the_revision() => _ordinary.AlertRevision.ShouldEqual(42);
    [Fact] void should_round_trip_the_disposition() => _ordinary.AlertDisposition.ShouldEqual(AlertDisposition.Retired);
    [Fact] void should_round_trip_the_quarantine() => _ordinary.QuarantineEpisodeId.ShouldEqual(_original.QuarantineEpisodeId);
    [Fact] void should_round_trip_the_quarantine_reason() => _ordinary.QuarantineReason.ShouldEqual(ObserverQuarantineReason.CursorAheadOfTail);
    [Fact] void should_keep_the_episode_the_reason_was_recorded_for() => _ordinary.QuarantineReasonEpisodeId.ShouldEqual(_original.QuarantineReasonEpisodeId);
}
