// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Events.EventSequences;

namespace Cratis.Chronicle.EventSequences.Copy.for_CopyEventSourceEventsStep;

public class when_copying_a_server_owned_type_to_system : given.the_job_step
{
    protected override EventSequenceId Destination => "Ｓｙｓｔｅｍ";

    protected override IEnumerable<AppendedEvent> SourceEvents() =>
        Enumerable.Range(1, 120).Select(index => SourceEvent((ulong)index, "ordinary"))
            .Append(SourceEvent(121, "kernel", typeof(EventRevised).GetEventType().Id));

    async Task Because() => await Perform();

    [Fact] void should_fail_the_copy() => _result.TryGetException(out _).ShouldBeTrue();
    [Fact] void should_not_append_the_events() => _appended.ShouldBeEmpty();
}
