// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using Cratis.Chronicle.Storage.Occurrences;

namespace Cratis.Chronicle.Occurrences.for_OccurrenceQueue.when_reading_all;

public class in_pages : given.a_queue_grain
{
    readonly List<string> _recorded = [];
    Occurrence[][] _pages;
    Occurrence[] _all;
    Occurrence[] _defaultPage;

    async Task Establish()
    {
        for (var index = 0; index < 5; index++)
        {
            var result = await _grain.Record($"page-{index}", "{\"value\":1}", OccurrenceKind.Application);
            _recorded.Add(result.Id);
        }
    }

    async Task Because()
    {
        var first = JsonSerializer.Deserialize<Occurrence[]>(await _grain.GetPage(null, 2))!;
        var second = JsonSerializer.Deserialize<Occurrence[]>(await _grain.GetPage(first[^1].Id.Value, 2))!;
        var third = JsonSerializer.Deserialize<Occurrence[]>(await _grain.GetPage(second[^1].Id.Value, 2))!;
        _pages = [first, second, third];
        _all = JsonSerializer.Deserialize<Occurrence[]>(await _grain.GetAll())!;
        _defaultPage = JsonSerializer.Deserialize<Occurrence[]>(await _grain.GetPage(null, OccurrenceQueue.DefaultPageSize))!;
    }

    [Fact] void should_bound_each_page() => _pages.Select(page => page.Length).SequenceEqual([2, 2, 1]).ShouldBeTrue();
    [Fact] void should_cover_every_occurrence_once() => _pages.SelectMany(page => page).Select(occurrence => occurrence.Id.Value).Order().SequenceEqual(_recorded.Order()).ShouldBeTrue();
    [Fact] void should_serve_get_all_as_the_first_page() => _all.Select(occurrence => occurrence.Id).SequenceEqual(_defaultPage.Select(occurrence => occurrence.Id)).ShouldBeTrue();
}
