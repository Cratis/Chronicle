// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Compliance;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.ProtectedValues.for_ReleaseKeys;

public class when_nested_operations_read_ahead : Specification
{
    readonly TaskCompletionSource<EncryptionKeyAtRevision?> _loaded = new();
    IEncryptionKeyStorage _keys;
    CacheEncryptionKeyStorage _cache;
    int _loads;

    void Establish()
    {
        _keys = Substitute.For<IEncryptionKeyStorage>();
        _keys.TryGetLatestFor(EventStoreName.NotSet, EventStoreNamespaceName.NotSet, Arg.Any<EncryptionKeyIdentifier>()).Returns(_ =>
        {
            _loads++;
            return _loaded.Task;
        });
        _cache = new(_keys);
    }

    async Task Because()
    {
        using var outer = ReleaseKeys.BeginScope();
        BeginReading("outer");
        using (ReleaseKeys.BeginScope()) BeginReading("inner");
        _loaded.SetResult(null);
        await ReleaseKeys.SettleEarlyReads();
    }

    [Fact] void should_share_one_limit() => _loads.ShouldEqual(32);

    void BeginReading(string prefix)
    {
        for (var index = 0; index < 20; index++)
        {
            ReleaseKeys.BeginReading(_cache, (EventStoreName.NotSet, EventStoreNamespaceName.NotSet, $"{prefix}-{index}"));
        }
    }
}
