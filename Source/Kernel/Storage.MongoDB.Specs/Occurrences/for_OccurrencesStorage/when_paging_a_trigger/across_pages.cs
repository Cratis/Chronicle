// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.MongoDB.EventSequences;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Storage.MongoDB.Occurrences.for_OccurrencesStorage.when_paging_a_trigger;

[Collection(ReplicaSetMongoDBCollection.Name)]
public class across_pages(ReplicaSetMongoDBFixture fixture) : given.an_occurrence_storage(fixture)
{
    readonly List<OccurrenceId> _recorded = [];
    Occurrence[][] _pages;
    Occurrence[] _last;

    async Task Establish()
    {
        OccurrenceState[] states = [OccurrenceState.Completed, OccurrenceState.Quarantined, OccurrenceState.Leased, OccurrenceState.Pending, OccurrenceState.Completed];
        for (var index = 0; index < states.Length; index++)
        {
            var id = new OccurrenceId($"page-{index}");
            await _storage.Record(_occurrence with { Id = id, State = states[index] });
            _recorded.Add(id);
        }

        await _storage.Record(_occurrence with { Id = new("other-page"), Trigger = new("other-trigger") });
    }

    async Task Because()
    {
        var storage = Recreate();
        var first = (await storage.GetPageForTrigger(_trigger, null, 2)).ToArray();
        var second = (await storage.GetPageForTrigger(_trigger, first[^1].Id, 2)).ToArray();
        var third = (await storage.GetPageForTrigger(_trigger, second[^1].Id, 2)).ToArray();
        _pages = [first, second, third];
        _last = (await storage.GetPageForTrigger(_trigger, third[^1].Id, 2)).ToArray();
    }

    [Fact] void should_bound_each_page() => _pages.Select(page => page.Length).SequenceEqual([2, 2, 1]).ShouldBeTrue();
    [Fact] void should_cover_every_occurrence_once() => _pages.SelectMany(page => page).Select(occurrence => occurrence.Id.Value).Order().SequenceEqual(_recorded.Select(id => id.Value).Order()).ShouldBeTrue();
    [Fact] void should_not_include_another_trigger() => _pages.SelectMany(page => page).All(occurrence => occurrence.Trigger == _trigger).ShouldBeTrue();
    [Fact] void should_end_with_an_empty_page_after_the_last() => _last.ShouldBeEmpty();
}
