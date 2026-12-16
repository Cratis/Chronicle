// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_the_identity_changes_before_staging : given.a_shared_pending_key
{
    FederationPendingKeyState? _staged;

    async Task Establish()
    {
        await SetInstalledSerial("first");
        _candidate = _candidate with { IdentitySerial = (await _registry.GetInstalledIdentity())!.Serial };
        await SetInstalledSerial("replacement");
    }

    async Task Because() => _staged = await _pendingKeys.Stage(_candidate, Operation);

    [Fact] void should_not_accept_the_key() => _staged.ShouldBeNull();
    [Fact] async Task should_not_persist_the_key() => (await _storage.Get()).ShouldBeNull();
}
