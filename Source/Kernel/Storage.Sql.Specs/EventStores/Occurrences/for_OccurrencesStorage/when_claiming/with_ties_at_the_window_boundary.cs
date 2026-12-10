// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Occurrences.for_OccurrencesStorage.when_claiming;

public class with_ties_at_the_window_boundary : given.an_occurrence_storage
{
    Occurrence[] _claimed;

    async Task Establish()
    {
        // The hash of "d" sorts first, but the original ID "a" must win.
        foreach (var id in new[] { "d", "b", "e", "c", "a" })
        {
            await _storage.Record(_occurrence with { Id = new(id) });
        }
    }

    async Task Because() => _claimed = (await _storage.Claim(_trigger, "worker", _now, TimeSpan.FromMinutes(1), 1, 1)).ToArray();

    [Fact] void should_break_the_tie_by_ordinal_id() => _claimed.Single().Id.Value.ShouldEqual("a");
}
