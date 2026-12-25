// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_a_batch_for_many_subjects;

public class and_the_key_of_a_subject_with_many_events_is_missing : given.a_batch_for_many_subjects
{
    AppendedEvent[] _released;

    protected override bool KeepsLoadedKeys => false;

    void Establish() => _loadRecordedKey = _ => null;

    async Task Because() => _released = await ReleaseReportingErasure(EventFor(0), EventFor(0), EventFor(0));

    [Fact] void should_not_release_any_value() => _released.Select(NameIn).ShouldEqual([string.Empty, string.Empty, string.Empty]);
    [Fact] void should_not_report_the_values_as_erased() => _released.SelectMany(@event => @event.ErasedProperties).ShouldBeEmpty();
    [Fact] void should_read_the_erasure_record_again_only_once() => _reads[SubjectAt(0)].ShouldEqual(2);
}
