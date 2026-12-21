// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Connections;
using Cratis.Chronicle.Contracts.Clients;
using Cratis.Chronicle.Contracts.ReadModelExplorer;

namespace Cratis.Chronicle.ReadModels.for_ReadModels.when_getting_bounded_snapshots_by_id;

public class and_it_is_a_projection : given.all_dependencies
{
    class Order
    {
        public int Quantity { get; set; }
    }

    AllSnapshotsForReadModelRequest _request;
    ReadModelSnapshotPage<Order> _page;

    void Establish()
    {
        var capabilities = (IKernelCapabilities)_eventStore.Connection;
        capabilities.CapabilitiesAreKnown.Returns(true);
        capabilities.Capabilities.Returns([KernelCapabilities.BoundedReadModelSnapshots]);
        _projections.HasFor<Order>().Returns(true);
        _services.ReadModelExplorer.AllSnapshotsForReadModel(Arg.Do<AllSnapshotsForReadModelRequest>(request => _request = request))
            .Returns(given.a_snapshot_response.AsResult(new ReadModelSnapshotResponse { Instance = "{\"Quantity\":2}", ContinuationToken = "next-page" }));
    }

    async Task Because() => _page = await _readModels.GetSnapshotsById<Order>("key", new(From: 0UL, To: 50UL, Limit: 1, ContinuationToken: new("previous-page")));

    [Fact] void should_send_the_supplied_bounds() =>
        (_request.From, _request.To, _request.Limit, _request.ContinuationToken).ShouldEqual(((ulong?)0, (ulong?)50, (int?)1, "previous-page"));

    [Fact] void should_return_the_snapshot() => _page.Snapshots.Single().Instance.Quantity.ShouldEqual(2);
    [Fact] void should_return_the_token_from_the_last_snapshot() => _page.ContinuationToken.ShouldEqual(new ReadModelSnapshotContinuationToken("next-page"));
    [Fact] void should_indicate_that_another_page_is_available() => _page.HasMore.ShouldBeTrue();
}
