// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModelExplorer;
using ProtoBuf;
using ContractEvent = Cratis.Chronicle.Contracts.ReadModelExplorer.Event;

namespace Cratis.Chronicle.ReadModelExplorer.for_AllSnapshotsForReadModelRequest;

public class when_reading_old_and_new_clients
{
    [Fact]
    public void should_read_a_legacy_request_without_bounds()
    {
        var request = RoundTrip<given.LegacyAllSnapshotsForReadModelRequest, AllSnapshotsForReadModelRequest>(new() { EventStore = "store" });
        (request.From, request.To, request.Limit, request.ContinuationToken).ShouldEqual((null, null, null, null));
    }

    [Fact]
    public void should_retain_the_original_request_fields_for_an_old_kernel()
    {
        var legacy = RoundTrip<AllSnapshotsForReadModelRequest, given.LegacyAllSnapshotsForReadModelRequest>(new()
        {
            EventStore = "store",
            Namespace = "namespace",
            ReadModel = "model",
            ReadModelKey = "key",
            EventSequenceId = "log",
            Grouping = "Event",
            From = 0,
            To = 62,
            Limit = 2,
            ContinuationToken = "token"
        });
        (legacy.EventStore, legacy.Namespace, legacy.ReadModel, legacy.ReadModelKey, legacy.EventSequenceId, legacy.Grouping)
            .ShouldEqual(("store", "namespace", "model", "key", "log", "Event"));
    }

    [Fact]
    public void should_retain_the_original_response_fields_for_an_old_client()
    {
        var correlation = Guid.Parse("b1f90c82-8a64-46bf-b18c-9d611792c54d");
        var legacy = RoundTrip<ReadModelSnapshotResponse, given.LegacyReadModelSnapshotResponse>(new()
        {
            Occurred = DateTimeOffset.UnixEpoch,
            CorrelationId = correlation,
            Instance = "{}",
            Events = [new ContractEvent { Content = "{\"example\":true}" }],
            ContinuationToken = "token"
        });
        ((DateTimeOffset)legacy.Occurred, legacy.CorrelationId, legacy.Instance, legacy.Events.Single().Content)
            .ShouldEqual((DateTimeOffset.UnixEpoch, correlation, "{}", "{\"example\":true}"));
    }

    static TReader RoundTrip<TWriter, TReader>(TWriter payload)
    {
        using var stream = new MemoryStream();
        Serializer.Serialize(stream, payload);
        stream.Position = 0;
        return Serializer.Deserialize<TReader>(stream);
    }
}
