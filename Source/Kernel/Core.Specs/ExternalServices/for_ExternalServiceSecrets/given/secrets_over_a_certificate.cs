// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Security;
using Microsoft.Extensions.Logging;

namespace Cratis.Chronicle.ExternalServices.for_ExternalServiceSecrets.given;

public class secrets_over_a_certificate : Specification
{
    protected const string Password = "the-basic-password";
    protected const string Token = "the-bearer-token";
    protected const string ClientSecret = "the-client-secret";
    protected const string DatabasePassword = "the-database-password";
    protected const string ApiKey = "the-api-key";
    protected const string OperationApiKey = "the-operation-api-key";
    protected const string Accept = "application/json";

    protected ExternalServiceSecrets _secrets;
    protected Encryption _encryption;
    X509Certificate2 _certificate;

    void Establish()
    {
        using var key = RSA.Create(2048);
        var request = new CertificateRequest("CN=chronicle-specs-external-services", key, HashAlgorithmName.SHA256, RSASignaturePadding.Pkcs1);
        _certificate = request.CreateSelfSigned(DateTimeOffset.UtcNow.AddDays(-1), DateTimeOffset.UtcNow.AddDays(1));
        _encryption = new Encryption(EncryptionCertificateRing.For(_certificate), Substitute.For<ILogger<Encryption>>());
        _secrets = new ExternalServiceSecrets(_encryption);
    }

    void Destroy() => _certificate.Dispose();

    protected static ExternalServiceDefinition Http(ExternalServiceAuthorization authorization) =>
        new(
            "service",
            "Service",
            new(
                ExternalServiceEndpointType.Http,
                new HttpEndpointConfiguration(
                    "https://service.example",
                    authorization,
                    new Dictionary<string, string> { ["X-Api-Key"] = ApiKey, ["Accept"] = Accept }),
                Writes: new(
                    true,
                    new Dictionary<string, ExternalServiceOperation>
                    {
                        ["Put"] = new(
                            ExternalServiceOperationRole.Upsert,
                            "PUT",
                            "/things/{key}",
                            new Dictionary<string, string> { ["X-Operation-Token"] = OperationApiKey, ["X-Tenant"] = "acme" })
                    })));

    protected static ExternalServiceDefinition Database() =>
        new("db", "Db", new(ExternalServiceEndpointType.PostgreSql, Database: new("host", 5432, "name", "user", DatabasePassword, new Dictionary<string, string>())));

    protected static ExternalServiceAuthorization Basic => new BasicAuthorization("user", Password);
    protected static ExternalServiceAuthorization Bearer => new BearerTokenAuthorization(Token);
    protected static ExternalServiceAuthorization OAuth => new OAuthAuthorization("https://authority", "client", ClientSecret) { Scope = "scope" };

    protected static string PasswordOf(ExternalServiceDefinition definition) => definition.Endpoint.Http!.Authorization.AsT0.Password.Value;
    protected static string TokenOf(ExternalServiceDefinition definition) => definition.Endpoint.Http!.Authorization.AsT1.Token.Value;
    protected static string ClientSecretOf(ExternalServiceDefinition definition) => definition.Endpoint.Http!.Authorization.AsT2.ClientSecret.Value;
    protected static string HeaderOf(ExternalServiceDefinition definition, string name) => definition.Endpoint.Http!.Headers[name];
    protected static string OperationHeaderOf(ExternalServiceDefinition definition, string name) => definition.Endpoint.Writes!.Operations["Put"].OperationHeaders[name];
}
