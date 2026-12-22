// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModelExplorer.for_ReadModelSnapshot.when_getting_all_snapshots_for_a_read_model;

public class and_the_limit_is_not_positive : given.a_projection_with_a_history
{
    Exception? _error;

    async Task Because() => _error = await Catch.Exception(() => Snapshots(limit: 0));

    [Fact] void should_refuse_the_request() => ((ReadModelSnapshotsRefused)_error!).Reason.ShouldEqual(ReadModelSnapshotRefusalReason.LimitInvalid);
}
