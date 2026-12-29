// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.System;

namespace Cratis.Chronicle.Releases;

/// <summary>
/// Knows the releases that cannot share a cluster with the releases before them, however the grain calls compare.
/// </summary>
/// <remarks>
/// Orleans does not negotiate serializers. The concept codec writes its own assembly-qualified name into every value, so the rename of
/// <c language="csharp">Cratis.Orleans</c> to <c language="csharp">Cratis.Choreography</c> in 19.123.1 split the wire in two: a silo of either side throws
/// <see cref="TypeLoadException"/> on a concept value from the other. The grain interface gate cannot see this, so the boundary is
/// recorded here and checked when a silo starts (#5666).
/// </remarks>
public static class ClusterReleaseBoundary
{
    /// <summary>
    /// The first release that names its serializers <c language="csharp">Cratis.Choreography</c>.
    /// </summary>
    public static readonly SemanticVersion SerializerRename = new(19, 123, 1);

    /// <summary>
    /// Gets the first release that releases dormant observers and wakes them from their durable subscription (decision 0034).
    /// </summary>
    /// <remarks>
    /// Dormant observers are released and woken only while every silo of the cluster runs one release at or after this one.
    /// </remarks>
    public static readonly SemanticVersion DormantObservers = new(19, 178, 0);

    /// <summary>
    /// Gets the first release that writes protected values with a verifiable managed-key identity (#4619).
    /// </summary>
    /// <remarks>
    /// Earlier silos cannot read that envelope, so it is written only while every silo runs one release at or after this one.
    /// </remarks>
    public static readonly SemanticVersion KeyIdentity = new(19, 179, 0);

    /// <summary>
    /// Gets the first release that writes protected values with an authenticated JSON kind (#4503).
    /// </summary>
    /// <remarks>
    /// Earlier silos cannot read v4, so it is written only while every silo runs one release at or after this one.
    /// </remarks>
    public static readonly SemanticVersion TypedProtectedValues = new(19, 196, 0);

    /// <summary>
    /// Gets the first release that persists the held-back delivery ledger in the observer state (#4583).
    /// </summary>
    /// <remarks>
    /// An earlier silo does not know the field and can finish a catch-up without clearing it, so an observer starts to persist it
    /// only while every silo runs one release at or after this one. A stored ledger is read back and kept current whatever runs.
    /// </remarks>
    public static readonly SemanticVersion HeldBackDeliveries = new(19, 254, 0);

    /// <summary>
    /// Gets the first release that reconciles event store subscriptions from committed history and serves withdrawal (#6948, #6982).
    /// </summary>
    public static readonly SemanticVersion CommittedSubscriptions = new(19, 263, 0);

    /// <summary>
    /// Gets the first release that folds and writes event store subscription contributions (#6973).
    /// </summary>
    /// <remarks>
    /// An earlier silo neither reads nor folds the contribution events and computes proof predecessors without them, so a contribution
    /// is accepted only while every silo runs one release at or after this one. The lowest prerelease of 19.268.0 is used, so that the
    /// prerelease images continuous integration builds before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion SubscriptionContributions = new(19, 268, 0, "0");

    /// <summary>
    /// Gets the first release that can resolve projection futures stored as event references (#7068).
    /// </summary>
    /// <remarks>
    /// An earlier silo reads a reference as an event without content, so references are stored only while every silo runs a
    /// release at or after this one; the releases can differ. The lowest prerelease of 19.274.0 is used, so that the prerelease images
    /// continuous integration builds before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion ProjectionFutureReferences = new(19, 274, 0, "0");

    /// <summary>
    /// Gets the first release that can park and re-admit projection futures (#6353).
    /// </summary>
    /// <remarks>
    /// An earlier silo cannot serve the parking calls and does not check parked futures for duplicates, so futures are parked only
    /// while every silo runs a release at or after this one. The lowest prerelease of 19.279.0 is used, so that the prerelease images
    /// continuous integration builds before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion ProjectionFutureParking = new(19, 279, 0, "0");

    /// <summary>
    /// The first release whose observer grain service can settle the writes it holds back for a read model key.
    /// </summary>
    /// <remarks>
    /// A floor that is too low would count silos that cannot settle writes. The lowest prerelease of 19.275.0 is used, so that the
    /// prerelease images continuous integration builds before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion SettleWrites = new(19, 275, 0, "0");

    /// <summary>
    /// The first release where a silo can tell whether it holds a client stream for an observer (#7287).
    /// </summary>
    /// <remarks>
    /// An earlier silo does not host <see cref="Clients.IObserverStreams"/>, so it cannot answer for its streams. The lowest
    /// prerelease of 19.279.0 is used, so that the prerelease images continuous integration builds before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion StoppedObserving = new(19, 279, 0, "0");

    /// <summary>
    /// The first release that reads stored DateTime keys from both PostgreSQL column types.
    /// </summary>
    /// <remarks>
    /// The lowest prerelease, so CI images built before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion PostgreSqlDateTimeKeys = new(19, 276, 6, "0");

    /// <summary>
    /// The first release that knows that the end of a step in a whole-observer replay is not a limit for its retry (#7340).
    /// </summary>
    /// <remarks>
    /// An earlier silo reports the end as the limit of the retry, which then never rebuilds the read model of a reducer. The lowest
    /// prerelease, so CI images built before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion WholeReplayEnd = new(19, 278, 2, "0");

    /// <summary>
    /// The first release that continues the partitions a reactor's whole-observer replay left unread (#7353).
    /// </summary>
    /// <remarks>
    /// An earlier silo can lose events that a replay continued by this release still has to read. The lowest prerelease, so CI images
    /// built before the release also reach it.
    /// </remarks>
    public static readonly SemanticVersion ContinuedReplays = new(19, 280, 3, "0");

    /// <summary>
    /// Gets the first release that stores the obligation to rebuild constraint indexes and serves the grain calls that settle it (#7096).
    /// </summary>
    /// <remarks>
    /// The lowest prerelease of 19.281.0 is used, so that the prerelease images continuous integration builds before the release
    /// also reach it.
    /// </remarks>
    public static readonly SemanticVersion ConstraintReindexObligations = new(19, 281, 0, "0");

    /// <summary>
    /// Finds the releases in a cluster that this release cannot exchange grain calls with because of a boundary.
    /// </summary>
    /// <param name="local">The release of this silo.</param>
    /// <param name="cluster">The releases the cluster publishes.</param>
    /// <returns>The incompatible releases, empty when there are none.</returns>
    public static IReadOnlyList<SemanticVersion> FindIncompatible(SemanticVersion local, ClusterReleaseSummary cluster)
    {
        if (local < SerializerRename)
        {
            return [];
        }

        return [.. cluster.Releases.Select(_ => _.Release).Where(release => release < SerializerRename)];
    }
}
