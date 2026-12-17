// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_replaying_pending_key_updates : given.a_federation_registry
{
    const string Slot = "pending-identity";

    [Theory]
    [InlineData("new-staging", true)]
    [InlineData(null, true)]
    [InlineData("old-staging", false)]
    async Task should_only_install_for_the_current_staging_or_as_a_legacy_install(string? installingStaging, bool applies)
    {
        var staged = new FederationPendingKeyStaged("enrollment", DateTimeOffset.UtcNow, "new-staging", "wrapped");
        Seed(Slot, staged);
        Seed("identity", Installed("certificate", installingStaging));
        using var lagging = CreateCertificateRegistry();

        (await lagging.GetPendingKey()).ShouldEqual(applies ? null : staged);
        ((await lagging.GetInstalledIdentity())?.Serial).ShouldEqual(applies ? "certificate" : null);
    }

    [Fact]
    async Task should_ignore_a_replayed_staging_for_the_previous_identity_and_a_stale_clear()
    {
        var now = DateTimeOffset.UtcNow;
        using var lagging = CreateCertificateRegistry();
        Seed("identity", Installed("old-certificate"));
        (await lagging.GetInstalledIdentity())!.Serial.ShouldEqual("old-certificate");
        Seed(Slot, new FederationPendingKeyStaged("renewal", now, "old-staging", "wrapped", "old-certificate"));
        Seed("identity", Installed("new-certificate", "old-staging"));
        Seed(Slot, new FederationPendingKeyStaged("renewal", now, "obsolete-staging", "wrapped", "old-certificate"));
        var current = new FederationPendingKeyStaged("renewal", now, "new-staging", "wrapped", "new-certificate");
        Seed(Slot, current);
        Seed(Slot, new FederationPendingKeyCleared("old-staging"));
        Seed("identity", Installed("old-certificate", "old-staging"));

        (await lagging.GetPendingKey()).ShouldEqual(current);
        (await lagging.GetInstalledIdentity())!.Serial.ShouldEqual("new-certificate");
    }

    static FederationIdentityInstalled Installed(string serial, string? staging = null) =>
        new("subject", serial, default, default, "endpoint", "fingerprint", "authority", "certificate", "wrapped", "renewal", staging);
}
