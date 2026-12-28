// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.for_ProjectionFactory.when_creating;

public class and_all_without_unmatched_join_fallback_and_no_match : given.a_root_join
{
    protected override bool SubscribesToAll => true;
    protected override string EventJoinValue => "00000000-0000-0000-0000-000000000022";
    protected override string JoinSource => "00000000-0000-0000-0000-000000000033";

    async Task Because() => await ApplyJoin();

    [Fact] void should_not_write_a_row_for_the_unmatched_event() => _sink.Collection.ContainsKey(Guid.Parse(JoinSource)).ShouldBeFalse();
    [Fact] void should_leave_the_existing_row_untouched() => Root["name"].ShouldEqual("before");
}
