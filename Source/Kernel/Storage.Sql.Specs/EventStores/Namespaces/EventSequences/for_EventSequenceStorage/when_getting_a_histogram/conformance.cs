// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;
using Cratis.Chronicle.Storage.Identities;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences.for_EventSequenceStorage.when_getting_a_histogram;

public abstract class conformance : Specification
{
    static readonly DateTimeOffset[] _occurrences =
    [
        new(2024, 2, 28, 23, 59, 59, 999, 999, TimeSpan.Zero),
        new(2024, 2, 29, 0, 0, 0, TimeSpan.Zero),
        new(2024, 2, 29, 23, 59, 59, 999, 999, TimeSpan.Zero),
        new(2024, 3, 1, 0, 0, 0, TimeSpan.Zero),
        new(2024, 2, 29, 12, 0, 0, TimeSpan.FromHours(14)),
        new(2024, 12, 29, 23, 59, 59, 999, 999, TimeSpan.Zero),
        new(2024, 12, 30, 0, 0, 0, TimeSpan.Zero),
        new(2024, 12, 31, 23, 59, 59, 999, 999, TimeSpan.Zero),
        new(2025, 1, 1, 0, 0, 0, TimeSpan.Zero),
        new(2024, 12, 31, 20, 0, 0, TimeSpan.FromHours(-5)),
        new(2025, 1, 31, 23, 59, 59, 999, 500, TimeSpan.Zero),
        new(2025, 3, 31, 22, 30, 0, TimeSpan.FromHours(-5)),
        new(2025, 5, 5, 1, 30, 0, TimeSpan.FromHours(2)),
        new(2025, 5, 5, 10, 59, 59, 999, 999, TimeSpan.Zero),
        new(2025, 5, 5, 11, 0, 0, TimeSpan.Zero)
    ];

    static readonly DateTimeOffset _from = new(2024, 12, 30, 0, 0, 0, TimeSpan.Zero);
    static readonly DateTimeOffset _to = new(2025, 6, 1, 0, 0, 0, TimeSpan.Zero);

    readonly Dictionary<HistogramResolution, HistogramBucket[]> _buckets = [];
    HistogramBucket[] _filteredBuckets;
    IEventSequenceStorage _storage;

    protected IIdentityStorage Identities { get; } = Substitute.For<IIdentityStorage>();
    protected IEventTypesStorage EventTypes { get; } = Substitute.For<IEventTypesStorage>();

    protected abstract Task<IEventSequenceStorage> OpenStorage();

    protected virtual DateTimeOffset Stored(DateTimeOffset occurred) => occurred;

    async Task Establish()
    {
        Identities.GetFor(Arg.Any<IEnumerable<IdentityId>>()).Returns(Identity.System);
        _storage = await OpenStorage();
        var appended = await _storage.AppendMany(_occurrences.Select((occurred, index) => new EventToAppendToStorage(
            (ulong)index,
            EventSourceType.Default,
            index % 2 == 0 ? "even" : "odd",
            EventStreamType.All,
            EventStreamId.Default,
            new("order-placed", 1),
            CorrelationId.NotSet,
            [],
            [],
            [],
            Stored(occurred),
            new ExpandoObject(),
            EventHash.NotSet)));
        appended.IsSuccess.ShouldBeTrue();
    }

    async Task Because()
    {
        foreach (var resolution in Enum.GetValues<HistogramResolution>())
        {
            _buckets.Add(resolution, [.. await _storage.GetHistogram(resolution, EventSequenceQueryCriteria.Empty)]);
        }

        _filteredBuckets = [.. await _storage.GetHistogram(HistogramResolution.Week, new() { EventSourceId = "even", OccurredFrom = _from, OccurredTo = _to })];
    }

    [Fact]
    public void should_bucket_every_resolution_like_the_shared_truncation()
    {
        foreach (var (resolution, buckets) in _buckets)
        {
            buckets.ShouldEqual(Expected(_occurrences, resolution));
        }
    }

    [Fact] public void should_return_bucket_starts_in_utc() =>
        _buckets.Values.SelectMany(buckets => buckets).Concat(_filteredBuckets).All(bucket => bucket.Occurred.Offset == TimeSpan.Zero).ShouldBeTrue();

    [Fact] public void should_bucket_the_filtered_events_like_the_shared_truncation() =>
        _filteredBuckets.ShouldEqual(Expected(_occurrences.Where((occurred, index) => index % 2 == 0 && occurred >= _from && occurred < _to), HistogramResolution.Week));

    static HistogramBucket[] Expected(IEnumerable<DateTimeOffset> occurrences, HistogramResolution resolution) =>
    [
        .. occurrences.GroupBy(occurred => HistogramResolutions.Truncate(occurred, resolution))
            .OrderBy(group => group.Key)
            .Select(group => new HistogramBucket(group.Key, group.LongCount()))
    ];
}
