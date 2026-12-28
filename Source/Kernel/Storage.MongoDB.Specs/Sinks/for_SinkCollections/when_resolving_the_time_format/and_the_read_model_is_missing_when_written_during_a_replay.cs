// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_resolving_the_time_format;

public class and_the_read_model_is_missing_when_written_during_a_replay : given.sink_collections_over_a_substituted_database
{
    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish() => _collections.ResumeValidatedReplay();

    Task Because() => _collections.ResolvePrimaryFormat(createMissing: true).AsTask();

    [Fact] void should_create_it_as_text() => FormatIn(Primary).ShouldEqual(TimeOfDayFormat.Text);
    [Fact] void should_leave_the_shadow_alone() => FormatIn(Shadow).ShouldBeNull();
}
