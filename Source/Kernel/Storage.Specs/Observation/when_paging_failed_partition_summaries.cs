// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Storage.Observation;

/// <summary>
/// Exercises the same live summary traversal on each failed partition storage provider.
/// </summary>
public abstract class when_paging_failed_partition_summaries : Specification
{
    const string PayloadMarker = "private event content";
    static readonly DateTimeOffset _lastAttemptAt = new(2026, 1, 29, 14, 30, 0, TimeSpan.FromHours(2));
    static readonly ObserverId _firstObserver = "observer";
    static readonly ObserverId _secondObserver = "observer ";
    readonly FailedPartition _first = Failure(2, _firstObserver, "quarantined");
    readonly FailedPartition _second = Failure(4, _secondObserver, "second");
    readonly FailedPartition _third = Failure(6, _firstObserver, "third");
    FailedPartitionSummaryPage _firstPage;
    FailedPartitionSummaryPage _secondPage;
    FailedPartitionSummaryPage _end;
    FailedPartitionSummaryPage _filtered;
    FailedPartitionSummaryPage _changedPage;
    FailedPartitionSummaryPage _refreshed;
    FailedPartition? _detail;
    FailedPartition? _missing;

    /// <summary>
    /// Gets the failed partition storage under test.
    /// </summary>
    protected abstract IFailedPartitionsStorage Storage { get; }

    async Task Because()
    {
        _first.IsQuarantined = true;
        _first.Attempts =
        [
            new() { Occurred = _lastAttemptAt.AddMinutes(-1), Kind = FailureKind.Handling },
            new()
            {
                Occurred = _lastAttemptAt,
                Kind = FailureKind.Timeout,
                Messages = [PayloadMarker + new string('x', 200)],
                StackTrace = PayloadMarker
            }
        ];
        _third.Attempts = [new() { Kind = FailureKind.Disconnected }];
        await Storage.Save(_firstObserver, new() { Partitions = [_third, _first] });
        await Storage.Save(_secondObserver, new() { Partitions = [_second] });

        _firstPage = await Storage.GetSummariesFor(null, null, 2);
        var cursor = _firstPage.Items[^1].Id;
        _secondPage = await Storage.GetSummariesFor(null, cursor, 2);
        _end = await Storage.GetSummariesFor(null, _secondPage.Items[^1].Id, 2);
        _filtered = await Storage.GetSummariesFor(_firstObserver, _first.Id, 1);
        _detail = await Storage.GetById(_first.Id);
        _missing = await Storage.GetById(Id(9));

        var retried = Failure(2, _firstObserver, "quarantined");
        retried.IsQuarantined = true;
        retried.Attempts = [.. _first.Attempts, new()];
        await Storage.Save(_firstObserver, new() { Partitions = [retried, Failure(1, _firstObserver, "before cursor"), Failure(5, _firstObserver, "after cursor")] });
        _changedPage = await Storage.GetSummariesFor(null, cursor, 2);
        _refreshed = await Storage.GetSummariesFor(null, null, 2);
    }

    [Fact]
    public void should_page_in_identifier_order_and_count_all_matching_partitions()
    {
        _firstPage.Items.Select(item => item.Id).ShouldEqual([_first.Id, _second.Id]);
        _secondPage.Items.Select(item => item.Id).ShouldEqual([_third.Id]);
        _end.Items.ShouldBeEmpty();
        new[] { _firstPage.TotalCount, _secondPage.TotalCount, _end.TotalCount }.ShouldEqual([3L, 3L, 3L]);
        _filtered.TotalCount.ShouldEqual(2L);
        _filtered.Items.Select(item => item.Id).ShouldEqual([_third.Id]);
    }

    [Fact]
    public void should_return_only_summary_fields_with_the_retained_attempt_count()
    {
        _firstPage.Items.ShouldEqual<FailedPartitionSummary>([
            new FailedPartitionSummary(_first.Id, _firstObserver, _first.Partition, false, true, 2)
            {
                LastAttemptAt = _lastAttemptAt,
                LastFailureKind = FailureKind.Timeout
            },
            new FailedPartitionSummary(_second.Id, _secondObserver, _second.Partition, false, false, 0)]);
    }

    [Fact]
    public void should_expose_only_a_bounded_payload_free_error_description()
    {
        var glimpse = _firstPage.Items[0].LastErrorGlimpse;
        Assert.InRange(glimpse.Length, 1, 64);
        Assert.DoesNotContain(PayloadMarker, glimpse);
        _firstPage.Items[1].LastErrorGlimpse.ShouldEqual(string.Empty);
    }

    [Fact]
    public void should_read_only_the_requested_partition_with_its_attempts()
    {
        Assert.NotNull(_detail);
        _detail.Id.ShouldEqual(_first.Id);
        _detail.Attempts.Select(attempt => attempt.Kind).ShouldEqual<FailureKind>([FailureKind.Handling, FailureKind.Timeout]);
        Assert.StartsWith(PayloadMarker, _detail.LastAttempt.Messages.Single());
        Assert.Null(_missing);
    }

    [Fact]
    public void should_continue_past_the_cursor_even_when_failures_are_retried_or_inserted()
    {
        _changedPage.Items.Select(item => item.Id).ShouldEqual([Id(5), _third.Id]);
        _changedPage.TotalCount.ShouldEqual(5L);
        _refreshed.Items.Select(item => (item.Id, item.AttemptCount)).ShouldEqual([(Id(1), 0), (_first.Id, 3)]);
    }

    static FailedPartition Failure(byte position, ObserverId observer, string partition) => new()
    {
        Id = Id(position),
        ObserverId = observer,
        Partition = partition
    };

    /// <summary>
    /// Orders these fixtures the same way under providers with different GUID byte ordering.
    /// </summary>
    /// <param name="position">The relative sort position.</param>
    /// <returns>The identifier.</returns>
    static FailedPartitionId Id(byte position) => new(new Guid(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, position));
}
