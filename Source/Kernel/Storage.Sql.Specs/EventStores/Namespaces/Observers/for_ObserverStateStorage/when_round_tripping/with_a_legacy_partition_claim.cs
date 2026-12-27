// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Nodes;
using Cratis.Chronicle.Storage.Observation;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.Observers.for_ObserverStateStorage.when_round_tripping;

public class with_a_legacy_partition_claim : Specification
{
    readonly PartitionClaim _claim = new("partition", ClaimHolderKind.PartitionReplay, null, new(3), 42, []);
    PartitionClaim _result;

    void Because()
    {
        var json = JsonSerializer.SerializeToNode(_claim, ObserverStateJson.Options)!.AsObject();
        json.Remove(nameof(PartitionClaim.WaitsUntil));
        _result = json.Deserialize<PartitionClaim>(ObserverStateJson.Options)!;
    }

    [Fact] void should_preserve_the_claim_without_a_wait() =>
        (_result with { PendingWork = _claim.PendingWork }).ShouldEqual(_claim);

    [Fact] void should_preserve_empty_pending_work() => _result.PendingWork.ShouldBeEmpty();
}
