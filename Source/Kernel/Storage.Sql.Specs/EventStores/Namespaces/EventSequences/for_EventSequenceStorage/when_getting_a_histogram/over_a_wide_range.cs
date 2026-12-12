// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_getting_a_histogram;

public class over_a_wide_range : Specification
{
    const int EventCount = 1_000;
    const int BucketCount = 42;

    readonly given.RecordingReads _reads = new();
    given.EventSequenceStorageHost _host;
    IEventSequenceStorage _storage;
    HistogramBucket[] _buckets;

    async Task Establish()
    {
        var identities = Substitute.For<IIdentityStorage>();
        identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _host = given.EventSequenceStorageHost.ForSqlite(identities, Substitute.For<IEventTypesStorage>(), _reads);
        _storage = _host.Open();
        var start = new DateTimeOffset(2025, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var appended = await _storage.AppendMany(Enumerable.Range(0, EventCount).Select(index => new EventToAppendToStorage(
            (ulong)index,
            EventSourceType.Default,
            "order",
            EventStreamType.All,
            EventStreamId.Default,
            new("order-placed", 1),
            CorrelationId.NotSet,
            [],
            [],
            [],
            start.AddHours(index),
            new ExpandoObject(),
            EventHash.NotSet)));
        appended.IsSuccess.ShouldBeTrue();
    }

    async Task Because() => _buckets = [.. await _storage.GetHistogram(HistogramResolution.Day, EventSequenceQueryCriteria.Empty)];

    void Destroy() => _host?.Dispose();

    [Fact] void should_return_one_bucket_per_day() => _buckets.Length.ShouldEqual(BucketCount);

    [Fact] void should_count_all_events() => _buckets.Sum(bucket => bucket.Count).ShouldEqual(EventCount);

    [Fact]
    void should_transfer_only_bucket_rows()
    {
        var groupedReader = _reads.Reads.Single(read => read.CommandText.Contains("GROUP BY", StringComparison.Ordinal));
        TestContext.Current.TestOutputHelper?.WriteLine($"Histogram reader: {groupedReader.ReadCount} Read calls for {_buckets.Length} bucket rows and {EventCount} matching events.");
        groupedReader.ReadCount.ShouldBeLessThanOrEqual(BucketCount + 1); // Includes the final unsuccessful read.
    }
}
