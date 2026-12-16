// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_deleting_the_pending_key_failed_after_installation : given.a_shared_pending_key
{
    FederationPendingKeyState? _result;

    async Task Establish()
    {
        await _pendingKeys.Stage(_candidate, Operation);
        await SetInstalledSerial("new-identity");
        var failingStorage = Substitute.For<IFederationPendingKeyStorage>();
        failingStorage.Delete().Returns(Task.FromException(new InvalidOperationException()));
        _system.FederationPendingKeys.Returns(failingStorage);
        _ = await Catch.Exception(() => _pendingKeys.Complete(_candidate.StagingId, Operation, discard: true));
        _system.FederationPendingKeys.Returns(_storage);
    }

    async Task Because() => _result = (await _pendingKeys.Acquire(Reason, StagedAt, (await _registry.GetInstalledIdentity())?.Serial, "reader")).Pending;

    [Fact] void should_not_return_the_old_key() => _result.ShouldBeNull();
    [Fact] async Task should_retry_removing_the_old_key() => (await _storage.Get()).ShouldBeNull();
}
