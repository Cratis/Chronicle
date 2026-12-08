// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_DatabaseNameCasing.when_resolving;

/// <summary>
/// Concurrent requests for distinct unseen names share database listings without changing the requested names.
/// </summary>
/// <remarks>
/// The first listing is held open until every caller has been released into <see cref="DatabaseNameCasing.Resolve"/>,
/// so the others ask while it is in flight and must share the one listing that follows it.
/// </remarks>
public class distinct_unseen_names_concurrently : Specification
{
    static readonly TimeSpan _timeout = TimeSpan.FromSeconds(10);
    readonly string[] _requested = [.. Enumerable.Range(0, 8).Select(index => $"Studio+es+Fresh{index}")];
    IMongoClient _client;
    CountdownEvent _asking;
    int _listingCount;
    string[] _resolved;

    void Establish()
    {
        _asking = new(_requested.Length);
        _client = Substitute.For<IMongoClient>();
        _client.ListDatabaseNames(Arg.Any<CancellationToken>()).Returns(_ =>
        {
            if (Interlocked.Increment(ref _listingCount) == 1)
            {
                _asking.Wait(_timeout).ShouldBeTrue();
            }

            return Substitute.For<IAsyncCursor<string>>();
        });
    }

    async Task Because()
    {
        _resolved = await Task.WhenAll(_requested.Select(Run)).WaitAsync(_timeout);
    }

    void Destroy() => _asking.Dispose();

    [Fact]
    void should_resolve_each_name_with_at_most_two_listings()
    {
        _resolved.SequenceEqual(_requested).ShouldBeTrue();
        _listingCount.ShouldBeLessThan(3);
    }

    Task<string> Run(string name) => Task.Factory.StartNew(
        () =>
        {
            _asking.Signal();
            return DatabaseNameCasing.Resolve(_client, name);
        },
        CancellationToken.None,
        TaskCreationOptions.LongRunning,
        TaskScheduler.Default);
}
