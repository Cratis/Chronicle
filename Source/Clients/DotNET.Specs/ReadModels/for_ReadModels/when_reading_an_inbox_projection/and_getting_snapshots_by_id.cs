// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModelExplorer;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_reading_an_inbox_projection;

public class and_getting_snapshots_by_id : given.an_inbox_projection
{
    void Establish() => _services.ReadModelExplorer.AllSnapshotsForReadModel(Arg.Any<AllSnapshotsForReadModelRequest>())
        .Returns(given.a_snapshot_response.AsResult());

    Task Because() => _readModels.GetSnapshotsById<InboxReadModel>(_key);

    [Fact] void should_request_snapshots_from_the_inbox_sequence() =>
        _services.ReadModelExplorer.Received(1).AllSnapshotsForReadModel(Arg.Is<AllSnapshotsForReadModelRequest>(request => request.EventSequenceId == InboxSequence));
}
