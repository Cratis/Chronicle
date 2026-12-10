// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Net.Security;
using System.Runtime.CompilerServices;
using System.Security.Authentication;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
using MongoDB.Driver;
using MongoDB.Driver.Core.Connections;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The value-comparable connection settings used to share a MongoDB client.
/// </summary>
/// <remarks>
/// <see cref="MongoClientSettings.ClusterConfigurator"/> is deliberately not part of the identity. Resolved scopes build
/// a new delegate on every resolution and the driver compares delegates by reference, so including it would create a
/// new client and connection pool per scope.
/// </remarks>
/// <param name="Servers">The formatted, order-insensitive server list.</param>
/// <param name="Credential">The credential the client authenticates with.</param>
/// <param name="UseTls">Whether TLS is used.</param>
/// <param name="AllowInsecureTls">Whether TLS certificate validation can be bypassed.</param>
/// <param name="Tls">The TLS settings snapshot.</param>
/// <param name="Proxy">The SOCKS5 proxy settings, which compare by host, port and authentication.</param>
/// <param name="ReplicaSetName">The replica set name.</param>
/// <param name="DirectConnection">Whether the connection is direct.</param>
/// <param name="LoadBalanced">Whether the deployment is load balanced.</param>
/// <param name="ServerApi">The server API version.</param>
/// <param name="ReadPreference">The read preference.</param>
/// <param name="ReadConcern">The read concern.</param>
/// <param name="WriteConcern">The write concern.</param>
internal sealed record MongoDBClientIdentity(
    string Servers,
    MongoCredential? Credential,
    bool UseTls,
    bool AllowInsecureTls,
    MongoDBClientIdentity.TlsIdentity? Tls,
    Socks5ProxySettings? Proxy,
    string? ReplicaSetName,
    bool DirectConnection,
    bool LoadBalanced,
    ServerApi? ServerApi,
    ReadPreference? ReadPreference,
    ReadConcern? ReadConcern,
    WriteConcern? WriteConcern)
{
    /// <summary>
    /// Gets the identity of a set of settings, independent of later changes to them.
    /// </summary>
    /// <param name="settings">The <see cref="MongoClientSettings"/> to describe.</param>
    /// <returns>The <see cref="MongoDBClientIdentity"/>.</returns>
    public static MongoDBClientIdentity From(MongoClientSettings settings) => new(
        string.Join('#', settings.Servers.Select(server => server.ToString()).Order()),
        settings.Credential,
        settings.UseTls,
        settings.AllowInsecureTls,
        TlsIdentity.From(settings.SslSettings),
        settings.Socks5ProxySettings,
        settings.ReplicaSetName,
        settings.DirectConnection,
        settings.LoadBalanced,
        settings.ServerApi,
        settings.ReadPreference,
        settings.ReadConcern,
        settings.WriteConcern);

    /// <inheritdoc/>
    public override string ToString() => nameof(MongoDBClientIdentity);

    /// <summary>
    /// A frozen comparison of the driver's TLS settings, with stricter reference equality for callbacks.
    /// </summary>
    /// <param name="Protocols">The enabled TLS protocols.</param>
    /// <param name="CheckCertificateRevocation">Whether certificate revocation is checked.</param>
    /// <param name="Certificates">The ordered SHA-256 thumbprints and private key presence of the client certificates.</param>
    /// <param name="ValidateServerCertificate">The server certificate validation callback.</param>
    /// <param name="SelectClientCertificate">The client certificate selection callback.</param>
    internal sealed record TlsIdentity(
        SslProtocols Protocols,
        bool CheckCertificateRevocation,
        string? Certificates,
        RemoteCertificateValidationCallback? ValidateServerCertificate,
        LocalCertificateSelectionCallback? SelectClientCertificate)
    {
        /// <summary>
        /// Snapshots the driver's TLS settings without retaining the mutable certificate collection.
        /// </summary>
        /// <param name="ssl">The TLS settings.</param>
        /// <returns>The TLS identity, or null when no TLS settings were supplied.</returns>
        public static TlsIdentity? From(SslSettings? ssl) => ssl is null
            ? null
            : new(
                ssl.EnabledSslProtocols,
                ssl.CheckCertificateRevocation,
                ssl.ClientCertificates is { } certificates ? string.Join(',', certificates.Select(DescribeCertificate)) : null,
                ssl.ServerCertificateValidationCallback,
                ssl.ClientCertificateSelectionCallback);

        /// <inheritdoc/>
        public bool Equals(TlsIdentity? other) => other is not null &&
            Protocols == other.Protocols &&
            CheckCertificateRevocation == other.CheckCertificateRevocation &&
            Certificates == other.Certificates &&
            ReferenceEquals(ValidateServerCertificate, other.ValidateServerCertificate) &&
            ReferenceEquals(SelectClientCertificate, other.SelectClientCertificate);

        /// <inheritdoc/>
        public override int GetHashCode() => HashCode.Combine(
            Protocols,
            CheckCertificateRevocation,
            Certificates,
            RuntimeHelpers.GetHashCode(ValidateServerCertificate),
            RuntimeHelpers.GetHashCode(SelectClientCertificate));

        static string DescribeCertificate(X509Certificate? certificate) =>
            $"{certificate?.GetCertHashString(HashAlgorithmName.SHA256)}:{(certificate as X509Certificate2)?.HasPrivateKey}";
    }
}
