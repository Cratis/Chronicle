// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_all_with_unmatched_join_fallback_and_no_match : given.a_root_join
{
    protected override bool UnmatchedJoinFallback => true;
    protected override string EventJoinValue => "00000000-0000-0000-0000-000000000022";
    protected override string JoinSource => "00000000-0000-0000-0000-000000000033";

    async Task Because() => await ApplyJoin();

    IDictionary<string, object?> Fallback => RowFor(Guid.Parse(JoinSource));

    [Fact] void should_resolve_the_join_as_unmatched() => _resolvedKey.JoinMatch.ShouldEqual(JoinMatch.UnmatchedWithFallback);
    [Fact] void should_write_a_row_under_the_event_source_id() => _sink.Collection.ContainsKey(Guid.Parse(JoinSource)).ShouldBeTrue();
    [Fact] void should_count_once_on_the_fallback_row() => Convert.ToInt64(Fallback["count"]).ShouldEqual(1L);
    [Fact] void should_not_apply_the_join_mappings() => Fallback.ContainsKey("name").ShouldBeFalse();
    [Fact] void should_leave_the_existing_row_untouched() => Root["name"].ShouldEqual("before");
}
