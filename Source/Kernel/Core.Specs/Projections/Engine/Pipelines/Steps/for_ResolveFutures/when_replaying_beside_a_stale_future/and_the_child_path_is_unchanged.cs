// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Properties;

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_ResolveFutures.when_replaying_beside_a_stale_future;

public class and_the_child_path_is_unchanged : given.a_replay_beside_a_stale_future
{
    protected override PropertyPath PreviousChildPath => "children";

    protected override PropertyPath CurrentChildPath => "children";

    Task Because() => ReplayBesideStaleAndFromEmpty();

    [Fact] void should_park_the_child_like_a_replay_from_empty() => _stale.PendingAfterChild.ShouldEqual(_clean.PendingAfterChild);
    [Fact] void should_attach_the_same_children_as_a_replay_from_empty() => _stale.ChildIds.ShouldEqual(_clean.ChildIds);
    [Fact] void should_leave_the_same_pending_futures_as_a_replay_from_empty() => _stale.PendingAfterParent.ShouldEqual(_clean.PendingAfterParent);
}
