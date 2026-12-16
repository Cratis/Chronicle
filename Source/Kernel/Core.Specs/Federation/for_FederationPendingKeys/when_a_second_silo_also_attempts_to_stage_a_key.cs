// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Security;

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_a_second_silo_also_attempts_to_stage_a_key : given.a_shared_pending_key
{
    FederationPendingKeyState? _staged;

    Task Establish() => _pendingKeys.Stage(_candidate, Operation);

    async Task Because() => _staged = await _pendingKeys.Stage(_candidate with { StagingId = "another-attempt" }, "another-operation");

    [Fact] void should_not_accept_the_new_key() => _staged.ShouldBeNull();
    [Fact] async Task should_keep_the_original_for_retries() => (await _storage.Get())!.StagingId.ShouldEqual(_candidate.StagingId);
}
