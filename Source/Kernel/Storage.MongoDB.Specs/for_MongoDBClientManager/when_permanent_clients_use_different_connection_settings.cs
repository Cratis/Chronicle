// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB.for_MongoDBClientManager;

public class when_permanent_clients_use_different_connection_settings : given.a_client_manager
{
    [Fact]
    void should_not_share_strict_and_insecure_tls()
    {
        var strict = MongoClientSettings.FromConnectionString("mongodb://shared/?tls=true");
        var insecure = MongoClientSettings.FromConnectionString("mongodb://shared/?tls=true&tlsInsecure=true");

        ReferenceEquals(_manager.GetClientFor(strict), _manager.GetClientFor(insecure)).ShouldBeFalse();
    }

    [Theory]
    [InlineData("proxyHost=another-proxy&proxyPort=1080&proxyUsername=test&proxyPassword=example")]
    [InlineData("proxyHost=proxy&proxyPort=1081&proxyUsername=test&proxyPassword=example")]
    [InlineData("proxyHost=proxy&proxyPort=1080&proxyUsername=test&proxyPassword=another")]
    void should_not_share_when_proxy_host_port_or_authentication_differs(string proxyOptions)
    {
        var first = MongoClientSettings.FromConnectionString("mongodb://shared/?proxyHost=proxy&proxyPort=1080&proxyUsername=test&proxyPassword=example");
        var second = MongoClientSettings.FromConnectionString("mongodb://shared/?" + proxyOptions);

        ReferenceEquals(_manager.GetClientFor(first), _manager.GetClientFor(second)).ShouldBeFalse();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    void should_not_share_when_only_one_client_has_a_tls_callback(bool serverValidation)
    {
        var first = new MongoClientSettings { UseTls = true, SslSettings = new() };
        var second = first.Clone();
        if (serverValidation)
        {
            second.SslSettings.ServerCertificateValidationCallback = (_, _, _, errors) => errors == SslPolicyErrors.None;
        }
        else
        {
            second.SslSettings.ClientCertificateSelectionCallback = (_, _, certificates, _, _) => certificates[0];
        }

        ReferenceEquals(_manager.GetClientFor(first), _manager.GetClientFor(second)).ShouldBeFalse();
    }

    [Fact]
    void should_not_share_when_only_one_client_certificate_has_its_private_key()
    {
        using var key = ECDsa.Create();
        var request = new CertificateRequest("CN=test-client", key, HashAlgorithmName.SHA256);
        var now = DateTimeOffset.UtcNow;
        using var withKey = request.CreateSelfSigned(now.AddMinutes(-1), now.AddMinutes(1));
        using var withoutKey = X509CertificateLoader.LoadCertificate(withKey.RawData);
        var first = new MongoClientSettings { UseTls = true, SslSettings = new() { ClientCertificates = [withKey] } };
        var second = new MongoClientSettings { UseTls = true, SslSettings = new() { ClientCertificates = [withoutKey] } };

        ReferenceEquals(_manager.GetClientFor(first), _manager.GetClientFor(second)).ShouldBeFalse();
    }
}
