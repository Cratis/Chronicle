// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_resolving_the_time_format;

public class and_the_container_is_missing_while_dates_are_requested : given.sink_collections_over_a_substituted_database
{
    TimeOfDayFormat _result;

    async Task Because() => _result = await _collections.ResolveFormat();

    [Fact] void should_answer_dates() => _result.ShouldEqual(TimeOfDayFormat.Date);
    [Fact] void should_leave_the_container_missing() => FormatIn(Primary).ShouldBeNull();
}
