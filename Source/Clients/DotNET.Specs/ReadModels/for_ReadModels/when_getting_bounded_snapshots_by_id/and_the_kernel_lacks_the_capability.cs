// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.ReadModelExplorer;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_getting_bounded_snapshots_by_id;

public class and_the_kernel_lacks_the_capability : given.all_dependencies
{
    Exception _error;

    void Establish()
    {
        var capabilities = (IKernelCapabilities)_eventStore.Connection;
        capabilities.CapabilitiesAreKnown.Returns(true);
        capabilities.Capabilities.Returns([]);
        _projections.HasFor<object>().Returns(true);
    }

    async Task Because() => _error = await Catch.Exception(() => _readModels.GetSnapshotsById<object>("key", new(Limit: 1)));

    [Fact] void should_report_that_bounded_snapshots_are_unavailable() => _error.ShouldBeOfExactType<ReadModelSnapshotsCannotBeBounded>();
    [Fact] async Task should_not_send_the_query() => await _services.ReadModelExplorer.DidNotReceive().AllSnapshotsForReadModel(Arg.Any<AllSnapshotsForReadModelRequest>());
}
