// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.Storage.Compliance;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace Cratis.Chronicle.Federation.for_FederationPeerEnrollment;

public class when_renewal_responses_arrive_in_reverse_order : given.a_shared_pending_key
{
    readonly TaskCompletionSource<FederationIssuance> _firstIssued = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly TaskCompletionSource _deliverFirst = new(TaskCreationOptions.RunContinuationsAsynchronously);
    readonly given.FakeCertificateRegistry _authorityRegistry = new();
    given.KeyEncryptionKeyFile _kekFiles;
    FederationAuthority _authority;
    FederationEnrolledIdentities _firstIdentities;
    FederationEnrolledIdentities _secondIdentities;
    FederationPeerEnrollment _firstPeer;
    FederationPeerEnrollment _secondPeer;
    given.InProcessEnrollmentTransport _secondTransport;
    bool _firstRenewed;
    bool _secondRenewed;
    bool _wasBusy;
    string _firstSerial;
    string _activeSerial;

    async Task Establish()
    {
        var keys = new given.FakeAuthorityKeys();
        var options = new ChronicleOptions
        {
            Federation = new()
            {
                Enabled = true,
                Hosted = new()
                {
                    Enabled = true,
                    PublicEndpoint = "https://federation.example.com:35100",
                    TrustDomain = "example"
                }
            }
        };
        _authority = new(_authorityRegistry, keys, Options.Create(options), _clock, NullLogger<FederationAuthority>.Instance);
        _secondTransport = new(_authority, keys.Authority);
        var delayed = Substitute.For<IFederationEnrollmentTransport>();
        delayed.Renew(Arg.Any<Uri>(), Arg.Any<X509Certificate2>(), Arg.Any<X509Certificate2>(), Arg.Any<FederationRenewRequest>(), Arg.Any<CancellationToken>())
            .Returns(call => ReturnFirstLast(call.ArgAt<X509Certificate2>(2), call.Arg<FederationRenewRequest>()));

        _kekFiles = new();
        var path = _kekFiles.Create();
        var custody = Substitute.For<IEncryptionKeyStorage>();
        _firstIdentities = new(_registry, given.KeyEncryptionKeyFile.Protection(path, custody: custody), _grainFactory);
        _secondIdentities = new(_registry, given.KeyEncryptionKeyFile.Protection(path, custody: custody), _grainFactory);
        _firstPeer = new(_firstIdentities, delayed, _clock, NullLogger<FederationPeerEnrollment>.Instance);
        _secondPeer = new(_secondIdentities, _secondTransport, _clock, NullLogger<FederationPeerEnrollment>.Instance);
        await _secondPeer.Redeem((await _authority.CreateEnrollment("acme", "prod")).Code);
        _clock.Advance(TimeSpan.FromDays(8));
    }

    void Destroy()
    {
        _firstPeer.Dispose();
        _secondPeer.Dispose();
        _firstIdentities.Dispose();
        _secondIdentities.Dispose();
        _kekFiles.Dispose();
    }

    async Task Because()
    {
        var firstRenewal = _firstPeer.RenewIfDue();
        try
        {
            var firstIssuance = await _firstIssued.Task.WaitAsync(TimeSpan.FromSeconds(10), _clock);
            using var firstCertificate = X509CertificateLoader.LoadCertificate(Convert.FromBase64String(firstIssuance.Certificate));
            _firstSerial = firstCertificate.SerialNumber;
            _wasBusy = !await _secondPeer.RenewIfDue();
            _clock.Advance(FederationPendingKeys.LeaseDuration);
            _secondRenewed = await _secondPeer.RenewIfDue();
        }
        finally
        {
            _deliverFirst.TrySetResult();
            _firstRenewed = await firstRenewal;
        }

        _activeSerial = (await _secondIdentities.Get())!.Serial;
    }

    [Fact] void should_send_no_retry_while_busy() => (_wasBusy, _secondTransport.Renewals).ShouldEqual((true, 1));
    [Fact] void should_only_install_the_second_response() => (_firstRenewed, _secondRenewed).ShouldEqual((false, true));
    [Fact] async Task should_keep_the_unrevoked_identity() =>
        ((await _authorityRegistry.FindIssuedCertificate(_firstSerial))!.Revoked, (await _authorityRegistry.FindIssuedCertificate(_activeSerial))!.Revoked)
            .ShouldEqual((true, false));

    async Task<FederationIssuance> ReturnFirstLast(X509Certificate2 presented, FederationRenewRequest request)
    {
        var issuance = await _authority.Renew(presented.RawData, Convert.FromBase64String(request.Csr));
        _firstIssued.SetResult(issuance);
        await _deliverFirst.Task;
        return issuance;
    }
}
