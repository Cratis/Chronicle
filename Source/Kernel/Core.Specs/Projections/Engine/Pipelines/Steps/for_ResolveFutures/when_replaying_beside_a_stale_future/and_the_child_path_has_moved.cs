// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_replaying_beside_a_stale_future;

/// <summary>
/// #6355: the facts below describe the divergence; Phase 2 turns them into equivalence facts.
/// </summary>
public class and_the_child_path_has_moved : given.a_replay_beside_a_stale_future
{
    protected override PropertyPath PreviousChildPath => "children";

    protected override PropertyPath CurrentChildPath => "items";

    Task Because() => ReplayBesideStaleAndFromEmpty();

    [Fact] void should_store_no_child_where_a_replay_from_empty_stores_one() => _stale.ChildIds.ShouldEqual(string.Empty);
    [Fact] void should_store_one_child_in_a_replay_from_empty() => _clean.ChildIds.ShouldEqual("child-1");
    [Fact] void should_not_park_the_child_at_the_current_path() => _stale.PendingAfterChild.ShouldEqual("[children]@1");
    [Fact] void should_keep_the_obsolete_future_pending() => _stale.PendingAfterParent.ShouldEqual("[children]@1");
    [Fact] void should_leave_nothing_pending_in_a_replay_from_empty() => _clean.PendingAfterParent.ShouldEqual(string.Empty);
}
