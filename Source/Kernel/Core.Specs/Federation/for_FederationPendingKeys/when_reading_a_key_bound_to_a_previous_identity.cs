// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_reading_a_key_bound_to_a_previous_identity : given.a_shared_pending_key
{
    FederationPendingKeyState? _result;

    async Task Establish()
    {
        await SetInstalledSerial("first");
        await _pendingKeys.Stage(_candidate with { IdentitySerial = "first" }, Operation);
        await SetInstalledSerial("replacement");
    }

    async Task Because() => _result = (await _pendingKeys.Acquire(Reason, StagedAt, (await _registry.GetInstalledIdentity())?.Serial, "reader")).Pending;

    [Fact] void should_not_return_the_key() => _result.ShouldBeNull();
    [Fact] async Task should_delete_the_key_from_storage() => (await _storage.Get()).ShouldBeNull();
}
