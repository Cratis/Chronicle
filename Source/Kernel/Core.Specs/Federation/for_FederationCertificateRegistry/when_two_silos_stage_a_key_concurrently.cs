// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Federation.for_FederationCertificateRegistry;

public class when_two_silos_stage_a_key_concurrently : given.a_federation_registry
{
    string? _loserPublicKey;
    string? _winnerPublicKey;
    string? _loserStaging;
    string? _winnerStaging;

    async Task Because()
    {
        var now = DateTimeOffset.UtcNow;
        using var kekFiles = new given.KeyEncryptionKeyFile();
        var protection = given.KeyEncryptionKeyFile.Protection(kekFiles.Create(), custody: Substitute.For<IEncryptionKeyStorage>());
        var delayedProtection = Substitute.For<IFederationKeyProtection>();
        var wrapping = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var resume = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        delayedProtection.Protect(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(async call =>
            {
                wrapping.SetResult();
                await resume.Task;
                return await protection.Protect(call.ArgAt<byte[]>(0), call.ArgAt<string>(1), call.ArgAt<string>(2), call.ArgAt<string>(3));
            });
        delayedProtection.Unprotect(Arg.Any<byte[]>(), Arg.Any<string>(), Arg.Any<string>(), Arg.Any<string>())
            .Returns(call => protection.Unprotect(call.ArgAt<byte[]>(0), call.ArgAt<string>(1), call.ArgAt<string>(2), call.ArgAt<string>(3)));
        using var firstRegistry = CreateCertificateRegistry();
        using var secondRegistry = CreateCertificateRegistry();
        using var first = new FederationEnrolledIdentities(firstRegistry, delayedProtection);
        using var second = new FederationEnrolledIdentities(secondRegistry, protection);

        var losingStage = first.StagePendingKey("enrollment", now, now, null);
        await wrapping.Task;
        try
        {
            var winner = (await second.StagePendingKey("enrollment", now, now, null))!.Value;
            using (winner.Key)
            {
                _winnerPublicKey = winner.Key.ExportSubjectPublicKeyInfoPem();
                _winnerStaging = winner.StagingId;
            }
        }
        finally
        {
            resume.SetResult();
        }

        var loser = (await losingStage)!.Value;
        using (loser.Key)
        {
            _loserPublicKey = loser.Key.ExportSubjectPublicKeyInfoPem();
            _loserStaging = loser.StagingId;
        }
    }

    [Fact] void should_use_the_winners_key_on_both_silos() => _loserPublicKey.ShouldEqual(_winnerPublicKey);
    [Fact] void should_return_the_winners_staging_id_to_both_silos() => _loserStaging.ShouldEqual(_winnerStaging);
}
