// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Immutable;

namespace Cratis.Chronicle.Benchmarks.Shape;

/// <summary>
/// A client's registration requests for one namespace.
/// </summary>
public sealed class ShapeSession
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ShapeSession"/> class.
    /// </summary>
    /// <param name="namespace">The namespace to register in.</param>
    /// <param name="connectionId">The client connection identifier.</param>
    /// <param name="registrant">The application registering the projections.</param>
    /// <param name="waves">The registration waves in barrier order.</param>
    internal ShapeSession(string @namespace, string connectionId, string registrant, ImmutableArray<ShapeWave> waves)
    {
        Namespace = @namespace;
        ConnectionId = connectionId;
        Registrant = registrant;
        Waves = waves;
    }

    /// <summary>
    /// Gets the namespace targeted by this session.
    /// </summary>
    public string Namespace { get; }

    /// <summary>
    /// Gets the client connection identifier.
    /// </summary>
    public string ConnectionId { get; }

    /// <summary>
    /// Gets the application registering the full projection set.
    /// </summary>
    public string Registrant { get; }

    /// <summary>
    /// Gets the registration waves in barrier order.
    /// </summary>
    public ImmutableArray<ShapeWave> Waves { get; }

    /// <summary>
    /// Gets the registration requests flattened in wave order.
    /// </summary>
    public IEnumerable<object> Requests => Waves.SelectMany(wave => wave.Requests);

    /// <summary>
    /// Measures the protobuf wire bytes and computes a digest of the registration requests.
    /// </summary>
    /// <returns>The message count, wire size, and SHA-256 digest.</returns>
    public ShapeMessageMeasure Measure() => ShapeDigest.Measure(Requests);
}
