// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.Queries;
using Cratis.Chronicle.Contracts.ReadModelExplorer;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_getting_bounded_snapshots_by_id;

public class and_the_kernel_refuses_the_continuation : given.all_dependencies
{
    Exception _error;

    void Establish()
    {
        var capabilities = (IKernelCapabilities)_eventStore.Connection;
        capabilities.CapabilitiesAreKnown.Returns(true);
        capabilities.Capabilities.Returns([KernelCapabilities.BoundedReadModelSnapshots]);
        _projections.HasFor<object>().Returns(true);
        _services.ReadModelExplorer.AllSnapshotsForReadModel(Arg.Any<AllSnapshotsForReadModelRequest>())
            .Returns(new QueryResult<IEnumerable<ReadModelSnapshotResponse>> { ExceptionMessages = [ReadModelSnapshotErrorCodes.ContinuationStale] });
    }

    async Task Because() => _error = await Catch.Exception(() => _readModels.GetSnapshotsById<object>("key", new(ContinuationToken: new("stale"))));

    [Fact] void should_report_the_typed_refusal() => ((ReadModelSnapshotsRefused)_error).Reason.ShouldEqual(ReadModelSnapshotRefusalReason.ContinuationStale);
}
