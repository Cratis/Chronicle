// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_DatabaseNameCasing.when_resolving;

/// <summary>
/// Concurrent requests for distinct unseen names share database listings without changing the requested names.
/// </summary>
public class distinct_unseen_names_concurrently : Specification
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    readonly string[] _requested = [.. Enumerable.Range(0, 8).Select(index => $"Studio+es+Fresh{index}")];
    IMongoClient _client;
    int _listingCount;
    string[] _resolved;

    void Establish()
    {
        _client = Substitute.For<IMongoClient>();
        _client.ListDatabaseNames(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            Interlocked.Increment(ref _listingCount);

            // Keep the listing in flight briefly so the released callers can contend for a refresh.
            Thread.Sleep(TimeSpan.FromMilliseconds(100));
            return Substitute.For<IAsyncCursor<string>>();
        });
    }

    async Task Because()
    {
        using var start = new Barrier(_requested.Length);
        _resolved = await Task.WhenAll(_requested.Select(name => Task.Factory.StartNew(
            () =>
            {
                start.SignalAndWait(_timeout).ShouldBeTrue();
                return DatabaseNameCasing.Resolve(_client, name);
            },
            CancellationToken.None,
            TaskCreationOptions.LongRunning,
            TaskScheduler.Default))).WaitAsync(_timeout);
    }

    [Fact]
    void should_resolve_each_name_with_at_most_two_listings()
    {
        _resolved.SequenceEqual(_requested).ShouldBeTrue();
        _listingCount.ShouldBeLessThan(3);
    }
}
