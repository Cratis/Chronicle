// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_resolving_the_time_format;

public class and_the_format_was_forgotten : given.sink_collections_over_a_substituted_database
{
    TimeOfDayFormat _result;

    void Establish() => Holds(Primary, TimeOfDayFormat.Date);

    async Task Because()
    {
        await _collections.ResolveFormat();
        Holds(Primary, TimeOfDayFormat.Text);
        _collections.ForgetFormat();
        _result = await _collections.ResolveFormat();
    }

    [Fact] void should_answer_what_the_container_holds_now() => _result.ShouldEqual(TimeOfDayFormat.Text);
}
