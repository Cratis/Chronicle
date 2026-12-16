// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Grpc.Net.Client;

namespace Cratis.Chronicle.Chaos;

/// <summary>Opens direct contract RPCs against both local development endpoints in turn.</summary>
/// <param name="connection">The local two-endpoint development connection string.</param>
internal sealed class GrpcShapeTransport(string connection) : IShapeTransport
{
    readonly Uri[] _addresses = Parse(connection);

    /// <inheritdoc/>
    public IShapeSession Open(string connectionId, int attempt) =>
        new GrpcShapeSession(GrpcChannel.ForAddress(_addresses[attempt % _addresses.Length]), connectionId);

    static Uri[] Parse(string connection)
    {
        const string prefix = "chronicle://";
        const string suffix = "/?development=true&disableTls=true";
        if (!connection.StartsWith(prefix, StringComparison.Ordinal) || !connection.EndsWith(suffix, StringComparison.Ordinal))
        {
            throw new ArgumentException("The shape worker requires a local two-kernel development connection.", nameof(connection));
        }

        var endpoints = connection[prefix.Length..^suffix.Length].Split(',');
        var addresses = endpoints.Select(endpoint => new Uri($"http://{endpoint}")).ToArray();
        if (addresses.Length != 2 || addresses[0] == addresses[1] || !addresses.All(IsLocalEndpoint))
        {
            throw new ArgumentException("The shape worker requires two distinct local kernel endpoints.", nameof(connection));
        }
        return addresses;
    }

    static bool IsLocalEndpoint(Uri address) =>
        address.IsLoopback && address.AbsolutePath == "/" && address.UserInfo.Length == 0 &&
        address.Query.Length == 0 && address.Fragment.Length == 0;
}
