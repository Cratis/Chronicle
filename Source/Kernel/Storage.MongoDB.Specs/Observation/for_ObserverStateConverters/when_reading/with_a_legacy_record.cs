// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Observation;
using MongoDB.Bson;
using MongoDB.Bson.Serialization;

using KernelObserverState = Cratis.Chronicle.Storage.Observation.ObserverState;

namespace Cratis.Chronicle.Storage.MongoDB.Observation.for_ObserverStateConverters.when_reading;

public class with_a_legacy_record : Specification
{
    ObserverState _saved;
    KernelObserverState _kernel;

    void Because()
    {
        var document = new KernelObserverState { Identifier = "observer", NextEventSequenceNumber = 42UL }.ToMongoDB().ToBsonDocument();
        var classMap = BsonClassMap.LookupClassMap(typeof(ObserverState));
        document.Remove(classMap.GetMemberMap(nameof(ObserverState.RunningStateChangedAt)).ElementName);
        document.Remove(classMap.GetMemberMap(nameof(ObserverState.QuarantineReason)).ElementName);
        document.Remove(classMap.GetMemberMap(nameof(ObserverState.PassedByPartitionJobs)).ElementName);
        _saved = BsonSerializer.Deserialize<ObserverState>(document);
        _kernel = _saved.ToKernel();
    }

    [Fact] void should_default_to_no_quarantine_reason() => _kernel.QuarantineReason.ShouldEqual(ObserverQuarantineReason.None);
    [Fact] void should_load_without_passed_ranges() => _kernel.PassedByPartitionJobs.ShouldBeNull();
    [Fact] void should_keep_the_legacy_cursor() => _kernel.NextEventSequenceNumber.Value.ShouldEqual(42UL);
    [Fact] void should_leave_the_timestamp_unknown() => _saved.RunningStateChangedAt.ShouldBeNull();
    [Fact] void should_still_convert_the_observer_state() => _kernel.Identifier.ShouldEqual((Concepts.Observation.ObserverId)"observer");
}
