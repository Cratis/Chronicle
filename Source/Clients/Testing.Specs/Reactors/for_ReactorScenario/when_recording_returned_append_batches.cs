// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Reactors;

namespace Cratis.Chronicle.Testing.Reactors.for_ReactorScenario;

public class when_recording_returned_append_batches : Specification
{
    ReactorScenario<RecordingReactor> _scenario;

    void Establish() => _scenario = new();

    async Task Because() =>
        await _scenario.Given.ForEventSource(EventSourceId.New()).Events(new ReservationMade("member"));

    void Destroy() => _scenario.Dispose();

    [Fact] void should_expose_the_ordered_batches_and_the_events_they_would_append()
    {
        var batches = _scenario.AppendBatchOutcomes;
        batches.Select(outcome => outcome.BatchIndex).ShouldEqual([0, 1]);
        batches[0].Events.ShouldBeEmpty();
        batches[1].Events.Single().ShouldBeOfExactType<MemberActivityRecorded>();
        batches.All(outcome => outcome.Result is null).ShouldBeTrue();
        _scenario.ProducedEvents.Count.ShouldEqual(1);
    }

    class RecordingReactor : IReactor
    {
        public AppendBatches React(ReservationMade _) => AppendBatches.Of([], [new MemberActivityRecorded()]);
    }
}
