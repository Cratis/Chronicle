// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using MongoDB.Driver;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// The value-comparable settings that decide which cluster a client talks to and how: two clients with an equal
/// identity are interchangeable, two with different identities never are.
/// </summary>
/// <remarks>
/// <see cref="MongoClientSettings.ClusterConfigurator"/> is deliberately not part of the identity. Resolved scopes build
/// a new delegate on every resolution and the driver compares delegates by reference, so including it would create a
/// new client and connection pool per scope. Everything that changes the target cluster is covered by the fields here.
/// </remarks>
/// <param name="Servers">The formatted, order-insensitive server list.</param>
/// <param name="Credential">The credential the client authenticates with.</param>
/// <param name="UseTls">Whether TLS is used.</param>
/// <param name="TlsProtocols">The enabled TLS protocols.</param>
/// <param name="CheckCertificateRevocation">Whether certificate revocation is checked.</param>
/// <param name="ClientCertificates">The thumbprints of the client certificates.</param>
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
    int TlsProtocols,
    bool CheckCertificateRevocation,
    string ClientCertificates,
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
    public static MongoDBClientIdentity From(MongoClientSettings settings)
    {
        var ssl = settings.SslSettings;
        var certificates = ssl?.ClientCertificates is { } found
            ? string.Join(',', found.Select(certificate => certificate.GetCertHashString()).Order(StringComparer.Ordinal))
            : string.Empty;

        return new(
            string.Join('#', settings.Servers.Select(server => server.ToString()).Order()),
            settings.Credential,
            settings.UseTls,
            (int?)ssl?.EnabledSslProtocols ?? 0,
            ssl?.CheckCertificateRevocation ?? false,
            certificates,
            settings.ReplicaSetName,
            settings.DirectConnection,
            settings.LoadBalanced,
            settings.ServerApi,
            settings.ReadPreference,
            settings.ReadConcern,
            settings.WriteConcern);
    }
}
