// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents a rehearsal or a branch as the branch catalog of a namespace holds it.
/// </summary>
/// <param name="Name">The <see cref="BranchName"/>; for a rehearsal the rehearsal name.</param>
/// <param name="Id">The <see cref="BranchId"/> supplied by the application; for a rehearsal its lowercased name.</param>
/// <param name="Kind">The <see cref="BranchKind"/>.</param>
/// <param name="Origin">The <see cref="BranchOrigin"/> it was forked from.</param>
/// <param name="ForkPoint">The sequence number of the origin's tail when the branch was started, or <see cref="EventSequenceNumber.Unavailable"/> for a rehearsal, which sees its origin live.</param>
/// <param name="Tags">The tags the application gave the branch.</param>
/// <param name="Lease">The <see cref="BranchLease"/>, or <see langword="null"/> for a rehearsal, which is exempt.</param>
/// <param name="Status">The <see cref="BranchStatus"/> last recorded.</param>
/// <param name="Suffix">The <see cref="BranchSuffix"/> its physical storage is named by.</param>
/// <param name="Started">When it was started.</param>
/// <param name="LeaseExpires">When its lease runs out, or <see langword="null"/> for a rehearsal.</param>
/// <param name="LastChanged">When its status, lease or registration last changed.</param>
/// <param name="AllowMerge">Whether it may be merged into main; always for a branch, opt-in for a rehearsal.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Branches.BranchDescriptor")]
public record BranchDescriptor(
    [Id(0)] BranchName Name,
    [Id(1)] BranchId Id,
    [Id(2)] BranchKind Kind,
    [Id(3)] BranchOrigin Origin,
    [Id(4)] EventSequenceNumber ForkPoint,
    [Id(5)] IEnumerable<string> Tags,
    [Id(6)] BranchLease? Lease,
    [Id(7)] BranchStatus Status,
    [Id(8)] BranchSuffix Suffix,
    [Id(9)] DateTimeOffset Started,
    [Id(10)] DateTimeOffset? LeaseExpires,
    [Id(11)] DateTimeOffset LastChanged,
    [Id(12)] bool AllowMerge)
{
    /// <summary>
    /// Gets the tail of main's event log when the branch was started: the same as <see cref="ForkPoint"/> for a branch of
    /// main and, for a branch of a rehearsal, how far the branch sees main through the instances the rehearsal has not
    /// changed. <see cref="EventSequenceNumber.Unavailable"/> for a rehearsal.
    /// </summary>
    [Id(13)]
    public EventSequenceNumber MainForkPoint { get; init; } = EventSequenceNumber.Unavailable;

    /// <summary>
    /// Gets a value indicating whether this is an ended branch whose storage still has to be removed.
    /// </summary>
    [Id(14)]
    public bool StorageRemovalPending { get; init; }

    /// <summary>
    /// Gets a value indicating whether this is a rehearsal.
    /// </summary>
    public bool IsRehearsal => Kind == BranchKind.Rehearsal;

    /// <summary>
    /// Gets when the branch becomes <see cref="BranchStatus.Expiring"/>, or <see langword="null"/> for a rehearsal.
    /// </summary>
    public DateTimeOffset? ExpiringFrom => LeaseExpires is null || Lease is null ? null : LeaseExpires - Lease.WarningWindow;

    /// <summary>
    /// Gets when the grace period after expiry ends and the branch is purged, or <see langword="null"/> for a rehearsal.
    /// </summary>
    public DateTimeOffset? GraceEnds => LeaseExpires is null || Lease is null ? null : LeaseExpires + Lease.GracePeriod;

    /// <summary>
    /// Create the catalog entry of a rehearsal.
    /// </summary>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <param name="allowMerge">Whether the rehearsal may be merged into main.</param>
    /// <param name="now">The current time.</param>
    /// <returns>The <see cref="BranchDescriptor"/>.</returns>
    /// <exception cref="InvalidRehearsalName">The name is not a valid rehearsal name.</exception>
    /// <remarks>A rehearsal always has main as its origin, so a rehearsal on a rehearsal cannot be expressed.</remarks>
    public static BranchDescriptor ForRehearsal(RehearsalName rehearsal, bool allowMerge, DateTimeOffset now) =>
        new(
            rehearsal,
            BranchId.ForRehearsal(rehearsal),
            BranchKind.Rehearsal,
            BranchOrigin.Main,
            EventSequenceNumber.Unavailable,
            [],
            null,
            BranchStatus.Active,
            BranchSuffix.For(rehearsal),
            now,
            null,
            now,
            allowMerge);

    /// <summary>
    /// Create the catalog entry of a branch.
    /// </summary>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/> supplied by the application.</param>
    /// <param name="origin">The <see cref="BranchOrigin"/>.</param>
    /// <param name="forkPoint">The origin's tail sequence number at the time of the fork.</param>
    /// <param name="tags">The tags.</param>
    /// <param name="lease">The required <see cref="BranchLease"/>.</param>
    /// <param name="now">The current time.</param>
    /// <param name="mainForkPoint">The tail of main's event log at the time of the fork, for a branch of a rehearsal; a branch of main uses its fork point.</param>
    /// <returns>The <see cref="BranchDescriptor"/>.</returns>
    /// <exception cref="InvalidBranchIdentity">The name or identifier is not usable.</exception>
    /// <exception cref="BranchLeaseRequired">There is no lease.</exception>
    /// <exception cref="InvalidBranchLease">The lease is not usable.</exception>
    public static BranchDescriptor ForBranch(
        BranchName name,
        BranchId id,
        BranchOrigin origin,
        EventSequenceNumber forkPoint,
        IEnumerable<string>? tags,
        BranchLease? lease,
        DateTimeOffset now,
        EventSequenceNumber? mainForkPoint = null)
    {
        var validLease = BranchLease.EnsureValid(lease);
        return new BranchDescriptor(
            BranchName.EnsureValid(name),
            BranchId.EnsureValid(id),
            BranchKind.Branch,
            origin,
            forkPoint,
            [.. (tags ?? []).Distinct(StringComparer.Ordinal)],
            validLease,
            BranchStatus.Active,
            BranchSuffix.For(origin, id),
            now,
            now + validLease.Duration,
            now,
            true)
        {
            MainForkPoint = origin.IsMain ? forkPoint : mainForkPoint ?? EventSequenceNumber.Unavailable
        };
    }

    /// <inheritdoc/>
    /// <remarks>The tags are compared by their content, so an entry read back from storage equals the one saved.</remarks>
    public virtual bool Equals(BranchDescriptor? other) =>
        other is not null &&
        Name == other.Name &&
        Id == other.Id &&
        Kind == other.Kind &&
        Origin == other.Origin &&
        ForkPoint == other.ForkPoint &&
        Tags.SequenceEqual(other.Tags, StringComparer.Ordinal) &&
        Lease == other.Lease &&
        Status == other.Status &&
        Suffix == other.Suffix &&
        Started == other.Started &&
        LeaseExpires == other.LeaseExpires &&
        LastChanged == other.LastChanged &&
        AllowMerge == other.AllowMerge &&
        MainForkPoint == other.MainForkPoint &&
        StorageRemovalPending == other.StorageRemovalPending;

    /// <inheritdoc/>
    public override int GetHashCode() => HashCode.Combine(Name, Id, Kind, Origin, ForkPoint, Status, Suffix, LeaseExpires);
}
