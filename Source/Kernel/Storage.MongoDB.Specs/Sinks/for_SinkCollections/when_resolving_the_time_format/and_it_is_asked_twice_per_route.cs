// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_resolving_the_time_format;

public class and_it_is_asked_twice_per_route : given.sink_collections_over_a_substituted_database
{
    void Establish()
    {
        Holds(Primary, TimeOfDayFormat.Date);
        Holds(Shadow, TimeOfDayFormat.Date);
    }

    async Task Because()
    {
        await _collections.ResolveFormat();
        await _collections.ResolveFormat();
        _collections.ResumeValidatedReplay();
        await _collections.ResolveFormat();
        await _collections.ResolveFormat();
    }

    [Fact] void should_look_up_the_read_model_once() => _lookups.Count(_ => _ == Primary).ShouldEqual(1);
    [Fact] void should_look_up_the_replay_shadow_once() => _lookups.Count(_ => _ == Shadow).ShouldEqual(1);
}
