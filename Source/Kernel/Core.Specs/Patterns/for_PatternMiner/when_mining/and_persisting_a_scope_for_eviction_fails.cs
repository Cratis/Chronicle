// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Patterns;

namespace Cratis.Chronicle.Patterns.for_PatternMiner.when_mining;

public class and_persisting_a_scope_for_eviction_fails : given.a_pattern_miner
{
    static readonly PatternGroupingKey _scope = "user-42";
    static readonly PatternGroupingKey _currentBatchScope = "other-user";

    IEnumerable<BehaviorPattern> _surviving;
    IEnumerable<BehaviorPattern> _currentBatchSurviving;

    protected override int? MaximumResidentScopes => 1;

    async Task Establish()
    {
        _patterns.RemoveAllExcept(_scope, Arg.Any<IEnumerable<FacetSetKey>>()).Returns(
            _ => Task.FromException(new InvalidOperationException("storage broke")),
            _ => Task.CompletedTask);
        await _miner.Mine([Features(_scope, "ApproveExpenseReport")]);
    }

    async Task Because()
    {
        await _miner.Mine([Features(_currentBatchScope, "SubmitExpenseReport")]);
        _surviving = await _miner.GetSurvivingPatterns(_scope);
        _currentBatchSurviving = await _miner.GetSurvivingPatterns(_currentBatchScope);
        await RunSupervisorCheck();
    }

    [Fact] void should_keep_the_scope_and_its_counts_when_eviction_fails() =>
        _surviving.Any(pattern => pattern.Occurrences.Value == 1).ShouldBeTrue();

    [Fact] void should_not_evict_the_current_batch_scope_to_make_room() => _currentBatchSurviving.ShouldNotBeEmpty();

    [Fact] async Task should_keep_the_scope_dirty_to_finish_persisting_on_the_next_flush() =>
        await _patterns.Received(2).RemoveAllExcept(_scope, Arg.Any<IEnumerable<FacetSetKey>>());
}
