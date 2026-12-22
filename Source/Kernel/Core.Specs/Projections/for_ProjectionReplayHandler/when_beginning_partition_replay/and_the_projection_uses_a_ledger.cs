// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Keys;

namespace Cratis.Chronicle.Projections.for_ProjectionReplayHandler.when_beginning_partition_replay;

[PerFactSpecificationLifecycle]
public class and_the_projection_uses_a_ledger : given.a_projection_replay_handler_with_projection
{
    static readonly Key _partition = "partition";

    void Establish() => _projection.SupportsExactlyOnceJoinWrites.Returns(true);

    [Fact]
    public async Task should_clear_only_at_the_start_of_the_replay()
    {
        await _handler.BeginReplayPartitionFor(_observerDetails, _partition);
        await _handler.EndReplayPartitionFor(_observerDetails, _partition);

        await _projectionPipeline.Received(1).ClearAppliedPartition(_partition);
    }

    [Fact]
    public async Task should_fail_the_replay_start_if_the_ledger_cannot_be_cleared()
    {
        var failure = new InvalidOperationException("injected");
        _projectionPipeline.ClearAppliedPartition(_partition).Returns(Task.FromException(failure));

        var error = await Catch.Exception(() => _handler.BeginReplayPartitionFor(_observerDetails, _partition));

        error.ShouldEqual(failure);
    }
}
