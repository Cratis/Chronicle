// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Changes;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Auditing;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Identities;
using Cratis.Chronicle.Concepts.Observation.Webhooks;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Logging.Abstractions;
using ContractWebhookDefinition = Cratis.Chronicle.Contracts.Observation.Webhooks.WebhookDefinition;

namespace Cratis.Chronicle.Observation.Webhooks.for_WebhookRegistrar.given;

/// <summary>
/// One stored webhook for each kind of secret, with the real encryption and the real comparison.
/// </summary>
public class stored_webhooks_with_secrets : a_webhook_registrar
{
    protected const string StoredSecret = "stored";
    protected const string BasicWebhook = "basic";
    protected const string BearerWebhook = "bearer";
    protected const string OAuthWebhook = "oauth";

    protected X509Certificate2 _activeCertificate;
    protected X509Certificate2 _previousCertificate;
    protected Dictionary<string, object> _appended;

    readonly List<X509Certificate2> _certificates = [];

    IWebhooks _webhooks;

    void Establish()
    {
        _activeCertificate = CreateCertificate("chronicle-specs-active");
        _previousCertificate = CreateCertificate("chronicle-specs-previous");
        _encryption = EncryptionWith(_activeCertificate, _previousCertificate);

        _storage.GetEventStore(Arg.Any<EventStoreName>()).Webhooks.Has(Arg.Any<WebhookId>()).Returns(true);
        _webhookDefinitionComparer = new WebhookDefinitionComparer(_storage, new ObjectComparer(), NullLogger<WebhookDefinitionComparer>.Instance);

        _appended = [];
        var eventSequence = Substitute.For<IEventSequence>();
        eventSequence.Append(
            Arg.Any<EventSourceId>(),
            Arg.Any<object>(),
            Arg.Any<CorrelationId>(),
            Arg.Any<IEnumerable<Causation>>(),
            Arg.Any<Identity>(),
            Arg.Any<IEnumerable<Tag>>(),
            Arg.Any<EventSourceType>(),
            Arg.Any<EventStreamType>(),
            Arg.Any<EventStreamId>()).Returns(call =>
            {
                _appended.Add(call.Arg<EventSourceId>().Value, call.ArgAt<object>(1));
                return AppendResult.Success(CorrelationId.New(), EventSequenceNumber.First);
            });
        _grainFactory.GetGrain<IEventSequence>(Arg.Any<string>()).Returns(eventSequence);

        _webhooks = Substitute.For<IWebhooks>();
        _grainFactory.GetGrain<IWebhooks>(Arg.Any<string>()).Returns(_webhooks);
        Store(StoredSecretWith(_encryption), StoredSecretWith(_encryption), StoredSecretWith(_encryption));

        _registrar = CreateRegistrar();
    }

    void Destroy() => _certificates.ForEach(_ => _.Dispose());

    protected static Encryption EncryptionWith(params X509Certificate2[] certificates) =>
        new(EncryptionCertificateRing.For(certificates), NullLogger<Encryption>.Instance);

    protected static string StoredSecretWith(IEncryption encryption) => encryption.Encrypt(StoredSecret);

    protected static bool IsProtectedBy(X509Certificate2 certificate, string value) =>
        value.StartsWith($"{Encryption.KeyIdPrefix}:{certificate.Thumbprint}:", StringComparison.Ordinal);

    protected void Store(string password, string token, string clientSecret) =>
        _webhooks.GetWebhookDefinitions().Returns(WebhooksWith(password, token, clientSecret).Select(_ => _.ToChronicle()).ToArray());

    protected Task Register(string secret) => _registrar.Add("test-event-store", WebhooksWith(secret, secret, secret));

    protected string RecordedPassword() => ((BasicAuthorizationSetForWebhook)_appended[BasicWebhook]).Password.Value;

    protected string RecordedToken() => ((BearerTokenAuthorizationSetForWebhook)_appended[BearerWebhook]).Token.Value;

    protected string RecordedClientSecret() => ((OAuthAuthorizationSetForWebhook)_appended[OAuthWebhook]).ClientSecret.Value;

    protected X509Certificate2 CreateCertificate(string name)
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest($"CN={name}", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        var certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        _certificates.Add(certificate);

        return certificate;
    }

    static ContractWebhookDefinition[] WebhooksWith(string password, string token, string clientSecret) =>
        [
            Webhook(BasicWebhook, new(new Contracts.Security.BasicAuthorization { Username = "user", Password = password })),
            Webhook(BearerWebhook, new(new Contracts.Security.BearerTokenAuthorization { Token = token })),
            Webhook(OAuthWebhook, new(new Contracts.Security.OAuthAuthorization
            {
                Authority = "https://authority.example",
                ClientId = "client",
                ClientSecret = clientSecret
            }))
        ];

    static ContractWebhookDefinition Webhook(
        string identifier,
        Contracts.Primitives.OneOf<Contracts.Security.BasicAuthorization, Contracts.Security.BearerTokenAuthorization, Contracts.Security.OAuthAuthorization> authorization) =>
        new()
        {
            Identifier = identifier,
            Target = new() { Url = "https://target.example", Authorization = authorization }
        };
}
