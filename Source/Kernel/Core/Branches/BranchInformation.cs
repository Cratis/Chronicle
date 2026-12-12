// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Queries.ModelBound;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Grpc;
using Cratis.Chronicle.Security;
using Cratis.Chronicle.Storage;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// Represents a rehearsal or branch as clients see it.
/// </summary>
/// <param name="Name">The name; for a rehearsal the rehearsal name.</param>
/// <param name="Id">The identifier supplied by the application; for a rehearsal its lowercased name.</param>
/// <param name="Kind">The <see cref="BranchKind"/>.</param>
/// <param name="Origin">What it was forked from: <c language="text">Main</c> or the name of a rehearsal.</param>
/// <param name="ForkPoint">The origin's tail sequence number at the time of the fork; unavailable for a rehearsal.</param>
/// <param name="Tags">The tags.</param>
/// <param name="LeaseDuration">How long it lives without being renewed; zero for a rehearsal, which has no lease.</param>
/// <param name="GracePeriod">How long it stays, read-only, after its lease ran out; zero for a rehearsal.</param>
/// <param name="Status">The <see cref="BranchStatus"/>.</param>
/// <param name="Suffix">The suffix its physical storage is named by.</param>
/// <param name="Started">When it was started.</param>
/// <param name="LeaseExpires">When its lease runs out; <see cref="DateTimeOffset.MaxValue"/> for a rehearsal.</param>
/// <param name="LastChanged">When its status, lease or registration last changed.</param>
/// <param name="AllowMerge">Whether it may be merged into main.</param>
/// <param name="Namespace">The namespace the rehearsal or branch is addressed as, which clients work in to append and read in it.</param>
[ReadModel]
[StoreAccess(StoreAccess.Read)]
[BelongsTo(WellKnownServices.Branches)]
public record BranchInformation(
    string Name,
    string Id,
    BranchKind Kind,
    string Origin,
    ulong ForkPoint,
    IEnumerable<string> Tags,
    TimeSpan LeaseDuration,
    TimeSpan GracePeriod,
    BranchStatus Status,
    string Suffix,
    DateTimeOffset Started,
    DateTimeOffset LeaseExpires,
    DateTimeOffset LastChanged,
    bool AllowMerge,
    string Namespace)
{
    /// <summary>
    /// Get a rehearsal or branch by name and identifier, with its status brought up to date.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="id">The <see cref="BranchId"/>.</param>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <returns>The branch, or <see langword="null"/> if there is none.</returns>
    public static async Task<BranchInformation?> GetBranch(EventStoreName eventStore, EventStoreNamespaceName @namespace, BranchName name, BranchId id, IGrainFactory grainFactory)
    {
        var branch = await grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(eventStore, @namespace)).Get(name, id);
        return branch is null ? null : BranchInformationConverters.ToBranchInformation(branch, @namespace);
    }

    /// <summary>
    /// Get the open rehearsals and branches with a name.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>.</param>
    /// <param name="name">The <see cref="BranchName"/>.</param>
    /// <param name="grainFactory">The <see cref="IGrainFactory"/> to get the branch catalog with.</param>
    /// <returns>The open rehearsals and branches with the name.</returns>
    public static async Task<IEnumerable<BranchInformation>> GetOpenBranches(EventStoreName eventStore, EventStoreNamespaceName @namespace, BranchName name, IGrainFactory grainFactory) =>
        (await grainFactory.GetGrain<IBranchCatalog>(new BranchCatalogKey(eventStore, @namespace)).GetOpen(name))
            .Select(branch => BranchInformationConverters.ToBranchInformation(branch, @namespace))
            .ToArray();

    /// <summary>
    /// Get every rehearsal and branch of a namespace, ended ones included, each with the status it has now.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/>.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>; a rehearsal or branch lists the catalog of the namespace it belongs to.</param>
    /// <param name="storage">The <see cref="IStorage"/> holding the branch catalog.</param>
    /// <returns>The rehearsals and branches, in the order they were started.</returns>
    /// <remarks>
    /// The status is worked out for the moment of asking and not recorded: the branch catalog records a lease running out
    /// when it next sweeps or is asked for the branch.
    /// </remarks>
    public static async Task<IEnumerable<BranchInformation>> AllBranches(EventStoreName eventStore, EventStoreNamespaceName @namespace, IStorage storage)
    {
        var owner = BranchScope.NamespaceOf(@namespace);
        var now = DateTimeOffset.UtcNow;
        return (await storage.GetEventStore(eventStore).GetNamespace(owner).Branches.GetAll())
            .Select(branch => BranchInformationConverters.ToBranchInformation(branch with { Status = BranchLifecycle.StatusAt(branch, now) }, owner))
            .OrderBy(branch => branch.Started)
            .ToArray();
    }
}
