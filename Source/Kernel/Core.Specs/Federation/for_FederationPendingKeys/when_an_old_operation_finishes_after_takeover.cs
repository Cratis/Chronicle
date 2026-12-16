// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_an_old_operation_finishes_after_takeover : given.a_shared_pending_key
{
    const string OtherOperation = "other-operation";

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_preserve_the_other_operations_lease(bool replaceKey)
    {
        await _pendingKeys.Stage(_candidate, Operation);
        _clock.Advance(FederationPendingKeys.LeaseDuration);
        await _pendingKeys.Acquire(Reason, replaceKey ? StagedAt.AddTicks(1) : StagedAt, null, OtherOperation);
        if (replaceKey)
        {
            await _pendingKeys.Stage(_candidate with { StagingId = "replacement" }, OtherOperation);
        }

        await _pendingKeys.Complete(_candidate.StagingId, Operation, discard: true);
        (await _storage.Get())!.OperationId.ShouldEqual(OtherOperation);
    }
}
