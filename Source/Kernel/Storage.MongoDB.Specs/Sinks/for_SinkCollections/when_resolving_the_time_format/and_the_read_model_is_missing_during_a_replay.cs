// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_resolving_the_time_format;

public class and_the_read_model_is_missing_during_a_replay : given.sink_collections_over_a_substituted_database
{
    TimeOfDayFormat _whenReading;
    TimeOfDayFormat? _afterReading;
    TimeOfDayFormat _whenAppearing;

    protected override TimeOfDayFormat Requested => TimeOfDayFormat.Text;

    void Establish() => _collections.ResumeValidatedReplay();

    async Task Because()
    {
        _whenReading = await _collections.ResolvePrimaryFormat(createMissing: false);
        _afterReading = FormatIn(Primary);
        Holds(Primary, TimeOfDayFormat.Date);
        _whenAppearing = await _collections.ResolvePrimaryFormat(createMissing: false);
    }

    [Fact] void should_answer_what_was_requested() => _whenReading.ShouldEqual(TimeOfDayFormat.Text);
    [Fact] void should_not_create_it_for_a_read() => _afterReading.ShouldBeNull();
    [Fact] void should_ask_again_once_it_is_there() => _whenAppearing.ShouldEqual(TimeOfDayFormat.Date);
}
