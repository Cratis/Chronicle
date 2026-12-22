// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_all_with_unmatched_join_fallback_and_a_match : given.a_root_join
{
    protected override bool UnmatchedJoinFallback => true;

    async Task Because() => await ApplyJoin();

    [Fact] void should_update_the_matched_row() => Root["name"].ShouldEqual("after");
    [Fact] void should_count_once_on_the_matched_row() => Convert.ToInt64(Root["count"]).ShouldEqual(1L);
    [Fact] void should_resolve_the_join_as_matched() => _resolvedKey.JoinMatch.ShouldEqual(JoinMatch.Matched);
    [Fact] void should_not_create_another_row() => _sink.Collection.Count.ShouldEqual(1);
}
