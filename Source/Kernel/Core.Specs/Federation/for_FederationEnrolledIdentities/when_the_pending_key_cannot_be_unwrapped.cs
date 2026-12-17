// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;

namespace Cratis.Chronicle.Federation.for_FederationEnrolledIdentities;

public class when_the_pending_key_cannot_be_unwrapped : Specification
{
    given.FakeCertificateRegistry _registry;
    (ECDsa Key, string StagingId)? _pending;
    FederationPendingKeyStaged? _winner;

    async Task Because()
    {
        _registry = new();
        var now = DateTimeOffset.UtcNow;
        var protection = Substitute.For<IFederationKeyProtection>();
        await _registry.Append("pending-identity", new FederationPendingKeyStaged("enrollment", now, "old-staging", "AAAA"));
        protection.Unprotect(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(async Task<byte[]> (_) =>
            {
                await _registry.Append("pending-identity", new FederationPendingKeyCleared("old-staging"));
                await _registry.Append("pending-identity", new FederationPendingKeyStaged("enrollment", now, "new-staging", "AAAA"));
                throw new CryptographicException();
            });
        using var identities = new FederationEnrolledIdentities(_registry, protection);

        _pending = await identities.GetPendingKey("enrollment", now.AddMinutes(-1), null);
        _winner = await _registry.GetPendingKey();
    }

    [Fact] void should_treat_the_unreadable_key_as_no_pending_key() => _pending.ShouldBeNull();
    [Fact] void should_keep_the_new_staging() => _winner!.StagingId.ShouldEqual("new-staging");
    [Fact] void should_only_clear_the_unreadable_staging() => _registry.Appended[^1].Event.ShouldEqual(new FederationPendingKeyCleared("old-staging"));
}
