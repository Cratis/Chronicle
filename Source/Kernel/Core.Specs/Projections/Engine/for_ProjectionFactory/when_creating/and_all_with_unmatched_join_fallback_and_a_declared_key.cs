// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_all_with_unmatched_join_fallback_and_a_declared_key : given.a_root_join
{
    static readonly Guid _declaredKey = Guid.Parse("00000000-0000-0000-0000-000000000022");

    protected override bool UnmatchedJoinFallback => true;
    protected override PropertyExpression EveryKey => "lookup.id";
    protected override string EventJoinValue => _declaredKey.ToString();
    protected override string JoinSource => "00000000-0000-0000-0000-000000000033";

    async Task Because() => await ApplyJoin();

    [Fact] void should_write_the_row_under_the_declared_key() => Convert.ToInt64(RowFor(_declaredKey)["count"]).ShouldEqual(1L);
    [Fact] void should_not_write_a_row_under_the_event_source_id() => _sink.Collection.ContainsKey(Guid.Parse(JoinSource)).ShouldBeFalse();
}
