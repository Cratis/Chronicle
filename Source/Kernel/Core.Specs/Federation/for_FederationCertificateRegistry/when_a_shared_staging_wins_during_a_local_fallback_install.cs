// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Storage.EventTypes;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_a_shared_staging_wins_during_a_local_fallback_install : given.a_federation_registry
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    async Task should_abandon_the_legacy_install_and_keep_the_winner(bool previouslyCleared)
    {
        const string slot = "pending-identity";
        var local = new FederationPendingKeyStaged("enrollment", DateTimeOffset.UtcNow, "local-staging", "wrapped");
        var winner = local with { StagingId = "shared-winner" };
        if (previouslyCleared)
        {
            Seed(slot, local with { StagingId = "old-staging" });
            Seed(slot, new FederationPendingKeyCleared("old-staging"));
        }

        _pendingAppend = (type, _) => AppendResult.Failed(CorrelationId.New(), new AppendError[] { new UnknownEventType(EventStoreName.System, type.Id).Message });
        using var localRegistry = CreateCertificateRegistry();
        await localRegistry.Append(slot, local);
        (await localRegistry.GetPendingKey()).ShouldEqual(local);
        _pendingAppend = null;
        using var otherRegistry = CreateCertificateRegistry();
        _beforeScopedIdentityAppend = () => otherRegistry.Append(slot, winner);

        await localRegistry.Append("identity", new FederationIdentityInstalled(
            "subject", "serial", default, default, "endpoint", "fingerprint", "authority", "certificate", "wrapped", "enrollment", local.StagingId));

        (await localRegistry.GetInstalledIdentity()).ShouldBeNull();
        (await localRegistry.GetPendingKey()).ShouldEqual(winner);
        (await otherRegistry.GetPendingKey()).ShouldEqual(winner);
    }
}
