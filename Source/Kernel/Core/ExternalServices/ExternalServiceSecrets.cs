// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Security.Cryptography;
using System.Text;
using Cratis.Chronicle.Concepts.ExternalServices;
using Cratis.Chronicle.Concepts.Security;
using Cratis.Chronicle.Security;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents an implementation of <see cref="IExternalServiceSecrets"/>.
/// </summary>
/// <param name="encryption">The <see cref="IEncryption"/> backed by the kernel's encryption certificate ring.</param>
[Singleton]
public class ExternalServiceSecrets(IEncryption encryption) : IExternalServiceSecrets
{
    static readonly string[] _sensitiveHeaderFragments =
    [
        "authorization",
        "auth",
        "token",
        "secret",
        "password",
        "passwd",
        "credential",
        "api-key",
        "apikey",
        "api_key",
        "cookie",
        "signature",
        "session",
        "private"
    ];

    /// <summary>
    /// Gets whether the value of a header is a credential and so is stored encrypted.
    /// </summary>
    /// <param name="name">The name of the header.</param>
    /// <returns>True for <c language="csharp">Authorization</c>, <c language="csharp">Proxy-Authorization</c>, <c language="csharp">Cookie</c> and any header whose name suggests a key, token, secret, password or signature.</returns>
    public static bool IsSensitiveHeader(string name) =>
        _sensitiveHeaderFragments.Any(fragment => name.Contains(fragment, StringComparison.OrdinalIgnoreCase));

    /// <summary>
    /// Gets whether a value is encrypted, that is, carries the key id of the certificate that wrote it.
    /// </summary>
    /// <param name="value">The stored value.</param>
    /// <returns>True when the value is encrypted.</returns>
    public static bool IsEncrypted(string value) =>
        value.StartsWith($"{Encryption.KeyIdPrefix}:", StringComparison.Ordinal) ||
        value.StartsWith($"{Encryption.EnvelopePrefix}:", StringComparison.Ordinal);

    /// <inheritdoc/>
    public ExternalServiceDefinition Protect(ExternalServiceDefinition definition, ExternalServiceDefinition? stored = null)
    {
        var name = definition.Name.Value;
        var endpoint = definition.Endpoint;
        var storedEndpoint = stored?.Endpoint;

        if (endpoint.Http is { } http)
        {
            var storedHttp = storedEndpoint?.Http;
            endpoint = endpoint with
            {
                Http = http with
                {
                    Authorization = ProtectAuthorization(name, http.Authorization, storedHttp?.Authorization),
                    Headers = ProtectHeaders(name, "header", http.Headers, storedHttp?.Headers)
                }
            };
        }

        if (endpoint.Database is { } database)
        {
            endpoint = endpoint with
            {
                Database = database with { Password = new Password(Protect(name, "password", database.Password.Value, storedEndpoint?.Database?.Password.Value)) }
            };
        }

        if (endpoint.Writes is { } writes)
        {
            var operations = writes.Operations.ToDictionary(
                _ => _.Key,
                _ => _.Value with
                {
                    Headers = ProtectHeaders(name, $"header of operation '{_.Key}'", _.Value.OperationHeaders, StoredOperationHeaders(storedEndpoint, _.Key))
                });
            endpoint = endpoint with { Writes = writes with { Operations = operations } };
        }

        return definition with { Endpoint = endpoint };
    }

    /// <inheritdoc/>
    public ExternalServiceDefinition Reveal(ExternalServiceDefinition definition)
    {
        var endpoint = definition.Endpoint;
        if (endpoint.Http is { } http)
        {
            endpoint = endpoint with
            {
                Http = http with
                {
                    Authorization = RevealAuthorization(http.Authorization),
                    Headers = http.Headers.ToDictionary(_ => _.Key, _ => Reveal(_.Value))
                }
            };
        }

        if (endpoint.Database is { } database)
        {
            endpoint = endpoint with { Database = database with { Password = new Password(Reveal(database.Password.Value)) } };
        }

        return definition with { Endpoint = endpoint };
    }

    /// <inheritdoc/>
    public ExternalServiceDefinition RevealOperations(ExternalServiceDefinition definition)
    {
        if (definition.Endpoint.Writes is not { } writes) return definition;

        var operations = writes.Operations.ToDictionary(
            _ => _.Key,
            _ => _.Value with { Headers = _.Value.OperationHeaders.ToDictionary(header => header.Key, header => Reveal(header.Value)) });
        return definition with { Endpoint = definition.Endpoint with { Writes = writes with { Operations = operations } } };
    }

    /// <inheritdoc/>
    public bool HasPlainTextSecrets(ExternalServiceDefinition definition)
    {
        var endpoint = definition.Endpoint;
        var plain = endpoint.Http?.Authorization.Match(
            basic => IsPlain(basic.Password.Value),
            bearer => IsPlain(bearer.Token.Value),
            oauth => IsPlain(oauth.ClientSecret.Value),
            _ => false,
            _ => false) ?? false;

        return plain ||
            endpoint.Http?.Headers.Any(_ => IsSensitiveHeader(_.Key) && IsPlain(_.Value)) == true ||
            IsPlain(endpoint.Database?.Password.Value ?? string.Empty) ||
            endpoint.Writes?.Operations.Values.Any(_ => _.OperationHeaders.Any(header => IsSensitiveHeader(header.Key) && IsPlain(header.Value))) == true;
    }

    static bool IsPlain(string value) => !string.IsNullOrEmpty(value) && !IsEncrypted(value);

    static IReadOnlyDictionary<string, string>? StoredOperationHeaders(ExternalServiceEndpoint? stored, string operation) =>
        stored?.Writes?.Operations.TryGetValue(operation, out var storedOperation) == true ? storedOperation.OperationHeaders : null;

    ExternalServiceAuthorization ProtectAuthorization(string service, ExternalServiceAuthorization authorization, ExternalServiceAuthorization? stored) =>
        authorization.Match(
            basic => (ExternalServiceAuthorization)(basic with { Password = new Password(Protect(service, "password", basic.Password.Value, stored?.IsT0 == true ? stored.AsT0.Password.Value : null)) }),
            bearer => (ExternalServiceAuthorization)(bearer with { Token = new Token(Protect(service, "token", bearer.Token.Value, stored?.IsT1 == true ? stored.AsT1.Token.Value : null)) }),
            oauth => (ExternalServiceAuthorization)(oauth with { ClientSecret = new ClientSecret(Protect(service, "client secret", oauth.ClientSecret.Value, stored?.IsT2 == true ? stored.AsT2.ClientSecret.Value : null)) }),
            _ => authorization,
            _ => authorization);

    ExternalServiceAuthorization RevealAuthorization(ExternalServiceAuthorization authorization) =>
        authorization.Match(
            basic => (ExternalServiceAuthorization)(basic with { Password = new Password(Reveal(basic.Password.Value)) }),
            bearer => (ExternalServiceAuthorization)(bearer with { Token = new Token(Reveal(bearer.Token.Value)) }),
            oauth => (ExternalServiceAuthorization)(oauth with { ClientSecret = new ClientSecret(Reveal(oauth.ClientSecret.Value)) }),
            _ => authorization,
            _ => authorization);

    Dictionary<string, string> ProtectHeaders(string service, string what, IReadOnlyDictionary<string, string> headers, IReadOnlyDictionary<string, string>? stored) =>
        headers.ToDictionary(
            _ => _.Key,
            _ => IsSensitiveHeader(_.Key)
                ? Protect(service, $"{what} '{_.Key}'", _.Value, stored is not null && stored.TryGetValue(_.Key, out var storedValue) ? storedValue : null)
                : _.Value);

    string Protect(string service, string what, string value, string? stored)
    {
        // A value that already carries a key id is encrypted; encrypting it again would hide it from the read path.
        if (string.IsNullOrEmpty(value) || IsEncrypted(value)) return value;

        string encrypted;
        try
        {
            encrypted = encryption.Encrypt(value);
        }
        catch (CryptographicException exception)
        {
            throw new ExternalServiceSecretNotEncryptable(service, what, exception);
        }

        // Encrypting the same value twice gives two different texts, so an unchanged value keeps its stored text
        // and registering a service again does not rewrite it.
        return stored is not null && IsEncrypted(stored) && Encryption.IsProtectedBySameCertificate(stored, encrypted) && Holds(stored, value)
            ? stored
            : encrypted;
    }

    string Reveal(string value) => IsEncrypted(value) ? encryption.Decrypt(value) : value;

    bool Holds(string stored, string value)
    {
        try
        {
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(encryption.Decrypt(stored)), Encoding.UTF8.GetBytes(value));
        }
        catch (Exception exception) when (exception is CryptographicException or FormatException or EncryptionCertificateNotInRing)
        {
            return false;
        }
    }
}
