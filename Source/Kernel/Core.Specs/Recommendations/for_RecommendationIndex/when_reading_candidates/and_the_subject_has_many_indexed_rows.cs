// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;
using Cratis.Chronicle.Concepts.Observation;
using Cratis.Chronicle.Concepts.Recommendations;
using Cratis.Chronicle.Observation.States;
using Cratis.Chronicle.Storage.Recommendations;

namespace Cratis.Chronicle.Recommendations.for_RecommendationIndex.when_reading_candidates;

public class and_the_subject_has_many_indexed_rows : Specification
{
    const int RowCount = 40;
    const int MissingEvery = 10;
    readonly RecommendationType _type = (RecommendationType)typeof(for_RecommendationsManager.given.ITheRecommendation);
    readonly ObserverId _subject = new("the-observer");
    readonly Dictionary<RecommendationId, TaskCompletionSource> _reads = [];
    IRecommendationStorage _storage;
    RecommendationIndex _index;
    List<RecommendationState> _rows;
    Task<IEnumerable<RecommendationState>> _pending;
    int _issuedBeforeAnyCompleted;
    IEnumerable<RecommendationState> _result;

    async Task Establish()
    {
        _storage = Substitute.For<IRecommendationStorage>();
        _rows = [];
        for (var i = 0; i < RowCount; i++)
        {
            var request = new ReplayCandidateRequest { ObserverId = _subject, ChangeId = $"change-{i}" };
            var row = new RecommendationState { Id = RecommendationId.New(), Type = _type, Request = request };
            _rows.Add(row);
            _reads[row.Id] = new(TaskCreationOptions.RunContinuationsAsynchronously);
        }
        _storage.GetAll().Returns(_rows.ToImmutableList());

        // Each read stays open until the spec releases it, so the number issued before the first completes is observable.
        _storage.Get(Arg.Any<RecommendationId>()).Returns(async call =>
        {
            var id = call.Arg<RecommendationId>();
            await _reads[id].Task;
            var position = _rows.FindIndex(_ => _.Id == id);
            return position % MissingEvery == 0 ? null : _rows[position];
        });
        _index = new RecommendationIndex(_storage);
        await _index.Find(_type, new ReplayCandidateRequest { ObserverId = _subject, ChangeId = "unindexed" });
    }

    async Task Because()
    {
        _pending = _index.CandidatesFor(new ReplayCandidateRequest { ObserverId = _subject, ChangeId = "unindexed" });
        _issuedBeforeAnyCompleted = _storage.ReceivedCalls().Count(_ => _.GetMethodInfo().Name == nameof(IRecommendationStorage.Get));
        foreach (var read in _reads.Values)
        {
            read.SetResult();
        }
        _result = await _pending;
    }

    [Fact] void should_issue_every_read_before_any_completes() => _issuedBeforeAnyCompleted.ShouldEqual(RowCount);
    [Fact] void should_return_only_rows_still_in_storage() => _result.Count().ShouldEqual(RowCount - (RowCount / MissingEvery));
    [Fact] void should_preserve_the_indexed_order() => _result.Select(_ => _.Id).ShouldEqual(_rows.Where((_, i) => i % MissingEvery != 0).Select(_ => _.Id));
}
