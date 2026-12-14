// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;

namespace Cratis.Chronicle.Patterns.for_PatternMiner.when_mining;

public class and_the_scope_was_evicted : given.a_pattern_miner
{
    static readonly PatternGroupingKey _scope = "user-42";
    static readonly FacetSetKey _establishedKey = new FacetSet([new(FacetName.CommandType, "ApproveExpenseReport")]).Key;

    BehaviorPattern[] _persisted = [];
    IEnumerable<BehaviorPattern> _surviving;

    protected override int? MaximumResidentScopes => 1;

    async Task Establish()
    {
        _patterns.GetForScope(_scope).Returns(_ => _persisted);
        _patterns.Save(Arg.Do<IEnumerable<BehaviorPattern>>(patterns => _persisted = [.. patterns.Where(pattern => pattern.GroupingKey == _scope)]))
            .Returns(Task.CompletedTask);

        await _miner.Mine(Enumerable.Repeat(Features(_scope, "ApproveExpenseReport"), 20));
        await _miner.Mine([Features("other-user", "SubmitExpenseReport")]);
    }

    async Task Because()
    {
        await _miner.Mine([Features(_scope, "ApproveExpenseReport")]);
        _surviving = await _miner.GetSurvivingPatterns(_scope);
    }

    [Fact] void should_count_the_new_event_on_top_of_the_established_behavior() =>
        _surviving.Single(pattern => pattern.Facets.Key == _establishedKey).Occurrences.Value.ShouldEqual(21L);
}
