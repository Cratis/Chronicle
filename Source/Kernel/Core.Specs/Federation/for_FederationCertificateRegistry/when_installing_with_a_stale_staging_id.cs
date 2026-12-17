// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_installing_with_a_stale_staging_id : given.a_federation_registry
{
    FederationPendingKeyStaged _winner;
    FederationPendingKeyStaged? _pending;
    FederationIdentityInstalled? _identity;

    async Task Because()
    {
        var now = DateTimeOffset.UtcNow;
        var stale = new FederationPendingKeyStaged("enrollment", now, "stale-staging", "wrapped");
        _winner = stale with { StagingId = "winning-staging" };
        using var registry = CreateCertificateRegistry();
        Seed("pending-identity", stale);
        _ = await registry.GetPendingKey();
        Seed("pending-identity", new FederationPendingKeyCleared(stale.StagingId));
        Seed("pending-identity", _winner);

        await registry.Append("identity", new FederationIdentityInstalled(
            "subject", "serial", default, default, "endpoint", "fingerprint", "authority", "certificate", "wrapped", "enrollment", stale.StagingId));

        _pending = await registry.GetPendingKey();
        _identity = await registry.GetInstalledIdentity();
    }

    [Fact] void should_not_append_the_stale_install() => _appended.Count.ShouldEqual(0);
    [Fact] void should_keep_the_current_pending_key() => _pending.ShouldEqual(_winner);
    [Fact] void should_not_install_the_identity() => _identity.ShouldBeNull();
}
