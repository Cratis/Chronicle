// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using System.Diagnostics;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Recommendations;

namespace Cratis.Chronicle.Recommendations.for_RecommendationIndex.when_reading_candidates;

public class and_the_subject_has_many_indexed_rows : Specification
{
    const int RowCount = 40;
    const int MissingEvery = 10;
    static readonly TimeSpan _readLatency = TimeSpan.FromMilliseconds(25);
    readonly RecommendationType _type = (RecommendationType)typeof(for_RecommendationsManager.given.ITheRecommendation);
    readonly ObserverId _subject = new("the-observer");
    IRecommendationStorage _storage;
    RecommendationIndex _index;
    List<RecommendationState> _rows;
    TimeSpan _elapsed;
    IEnumerable<RecommendationState> _result;

    async Task Establish()
    {
        _storage = Substitute.For<IRecommendationStorage>();
        _rows = [];
        for (var i = 0; i < RowCount; i++)
        {
            var request = new ReplayCandidateRequest { ObserverId = _subject, ChangeId = $"change-{i}" };
            _rows.Add(new RecommendationState { Id = RecommendationId.New(), Type = _type, Request = request });
        }
        _storage.GetAll().Returns(_rows.ToImmutableList());
        _storage.Get(Arg.Any<RecommendationId>()).Returns(async call =>
        {
            await Task.Delay(_readLatency);
            var id = call.Arg<RecommendationId>();
            var index = _rows.FindIndex(_ => _.Id == id);
            return index % MissingEvery == 0 ? null : _rows[index];
        });
        _index = new RecommendationIndex(_storage);
        await _index.Find(_type, new ReplayCandidateRequest { ObserverId = _subject, ChangeId = "unindexed" });
    }

    async Task Because()
    {
        var stopwatch = Stopwatch.StartNew();
        _result = await _index.CandidatesFor(new ReplayCandidateRequest { ObserverId = _subject, ChangeId = "unindexed" });
        _elapsed = stopwatch.Elapsed;
        Console.Error.WriteLine($"MEASURE candidates={RowCount} latency={_readLatency.TotalMilliseconds}ms elapsed={_elapsed.TotalMilliseconds:F0}ms");
    }

    [Fact] void should_return_only_rows_still_in_storage() => _result.Count().ShouldEqual(RowCount - (RowCount / MissingEvery));
    [Fact] void should_preserve_the_indexed_order() => _result.Select(_ => _.Id).ShouldEqual(_rows.Where((_, i) => i % MissingEvery != 0).Select(_ => _.Id));
    [Fact] void should_not_pay_the_read_latency_once_per_row() => _elapsed.ShouldBeLessThan(TimeSpan.FromMilliseconds(RowCount * _readLatency.TotalMilliseconds / 4));
    [Fact] void should_forget_the_missing_rows() => _storage.Received(RowCount).Get(Arg.Any<RecommendationId>());
}
