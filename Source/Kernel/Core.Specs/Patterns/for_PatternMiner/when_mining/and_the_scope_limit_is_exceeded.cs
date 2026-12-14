// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;

namespace Cratis.Chronicle.Patterns.for_PatternMiner.when_mining;

public class and_the_scope_limit_is_exceeded : given.a_pattern_miner
{
    static readonly PatternGroupingKey _first = "user-1";
    static readonly PatternGroupingKey _leastRecent = "user-2";
    static readonly PatternGroupingKey _new = "user-3";

    List<PatternGroupingKey> _residentScopes = [];

    protected override int? MaximumResidentScopes => 2;

    async Task Establish()
    {
        await _miner.Mine([Features(_first, "ApproveExpenseReport")]);
        await _miner.Mine([Features(_leastRecent, "ApproveExpenseReport")]);
        await _miner.Mine([Features(_first, "ApproveExpenseReport")]);
    }

    async Task Because()
    {
        await _miner.Mine([Features(_new, "ApproveExpenseReport")]);

        // Every mined scope in this case has surviving patterns while its sketch is resident.
        foreach (var scope in new[] { _first, _leastRecent, _new })
        {
            if ((await _miner.GetSurvivingPatterns(scope)).Any())
            {
                _residentScopes.Add(scope);
            }
        }
    }

    [Fact] void should_keep_only_the_two_most_recently_mined_scopes() => _residentScopes.ShouldEqual([_first, _new]);

    [Fact] async Task should_save_the_dirty_scope_being_evicted() =>
        await _patterns.Received(1).Save(Arg.Is<IEnumerable<BehaviorPattern>>(patterns =>
            patterns.Any(pattern => pattern.GroupingKey == _leastRecent && pattern.Occurrences.Value == 1)));

    [Fact] async Task should_remove_patterns_that_no_longer_survive_for_the_evicted_scope() =>
        await _patterns.Received(1).RemoveAllExcept(_leastRecent, Arg.Is<IEnumerable<FacetSetKey>>(keys => keys.Any()));
}
