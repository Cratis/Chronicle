// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_a_second_silo_also_attempts_to_stage_a_key : given.a_shared_pending_key
{
    bool _staged;

    Task Establish() => _pendingKeys.Stage(_candidate);

    async Task Because() => _staged = await _pendingKeys.Stage(_candidate with { StagingId = "another-attempt" });

    [Fact] void should_not_accept_the_new_key() => _staged.ShouldBeFalse();
    [Fact] async Task should_keep_the_original_for_retries() => (await _pendingKeys.Get(Reason, StagedAt)).ShouldEqual(_candidate);
}
