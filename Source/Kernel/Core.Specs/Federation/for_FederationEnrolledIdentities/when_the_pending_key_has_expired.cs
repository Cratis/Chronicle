// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_has_expired : Specification
{
    [Fact]
    async Task should_drop_the_expired_key_instead_of_reusing_it()
    {
        var registry = new given.FakeCertificateRegistry();
        var now = DateTimeOffset.UtcNow;
        await registry.Append("pending-identity", new FederationPendingKeyStaged("enrollment", now.AddDays(-2), "expired-staging", "AAAA"));
        using var identities = new FederationEnrolledIdentities(registry, Substitute.For<IFederationKeyProtection>());

        var pending = await identities.GetPendingKey("enrollment", now.AddDays(-1), null);

        pending.ShouldBeNull();
        (await registry.GetPendingKey()).ShouldBeNull();
    }
}
