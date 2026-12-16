// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_clearing_the_staged_key : given.a_shared_pending_key
{
    Task Establish() => _pendingKeys.Stage(_candidate, Operation);

    Task Because() => _pendingKeys.Complete(_candidate.StagingId, Operation, discard: true);

    [Fact] async Task should_delete_the_key_from_storage() => (await _storage.Get()).ShouldBeNull();
    [Fact] async Task should_no_longer_return_the_key() => (await _pendingKeys.Acquire(Reason, StagedAt, null, "reader")).Pending.ShouldBeNull();
}
