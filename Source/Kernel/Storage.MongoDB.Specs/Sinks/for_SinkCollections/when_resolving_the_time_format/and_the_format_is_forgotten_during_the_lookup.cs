// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.when_resolving_the_time_format;

public class and_the_format_is_forgotten_during_the_lookup : given.sink_collections_over_a_substituted_database
{
    TimeOfDayFormat? _known;

    void Establish() => Holds(Primary, TimeOfDayFormat.Date);

    async Task Because()
    {
        var release = new TaskCompletionSource();
        _holdNextLookup = release.Task;
        var resolving = _collections.ResolveFormat().AsTask();
        _collections.ForgetFormat();
        release.SetResult();
        await resolving;
        _known = _collections.KnownFormat;
    }

    [Fact] void should_not_remember_the_answer() => _known.ShouldBeNull();
}
