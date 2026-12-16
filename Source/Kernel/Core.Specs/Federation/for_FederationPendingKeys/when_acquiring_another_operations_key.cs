// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationPendingKeys;

public class when_acquiring_another_operations_key : given.a_shared_pending_key
{
    const string OtherOperation = "other-operation";
    FederationPendingKeyAcquisition _beforeExpiry;
    FederationPendingKeyAcquisition _afterExpiry;

    Task Establish() => _pendingKeys.Stage(_candidate, Operation);

    async Task Because()
    {
        _beforeExpiry = await _pendingKeys.Acquire(Reason, StagedAt, null, OtherOperation);
        _clock.Advance(FederationPendingKeys.LeaseDuration);
        _afterExpiry = await _pendingKeys.Acquire(Reason, StagedAt, null, OtherOperation);
    }

    [Fact] void should_back_off_while_the_lease_is_held() => _beforeExpiry.ShouldEqual(new FederationPendingKeyAcquisition(false, null));
    [Fact] void should_lease_the_same_key_after_expiry() => (_afterExpiry.Pending!.StagingId, _afterExpiry.Pending.OperationId).ShouldEqual((_candidate.StagingId, OtherOperation));
}
