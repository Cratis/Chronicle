// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_identity_changes_while_protecting_a_new_key : given.a_shared_pending_key
{
    FederationEnrolledIdentities _identities;
    string _originalSerial;
    FederationPendingKeyLease? _lease;

    async Task Establish()
    {
        await SetInstalledSerial("original");
        _originalSerial = (await _registry.GetInstalledIdentity())!.Serial;
        var protection = Substitute.For<IFederationKeyProtection>();
        protection.Protect(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(async _ =>
            {
                await SetInstalledSerial("newer");
                return [1, 2, 3];
            });
        _identities = new(_registry, protection, _grainFactory);
    }

    void Destroy()
    {
        _lease?.Dispose();
        _identities.Dispose();
    }

    async Task Because() => _lease = await _identities.LeasePendingKey(Reason, StagedAt, StagedAt, _originalSerial);

    [Fact] void should_not_lease_a_key_to_the_stale_operation() => _lease.ShouldBeNull();
    [Fact] async Task should_not_stage_the_key_against_the_newer_identity() => (await _storage.Get()).ShouldBeNull();
}
