// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Diagnostics.CodeAnalysis;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// Represents where data of a rehearsal or a branch lives: the namespace it belongs to, the rehearsal and the branch.
/// </summary>
/// <remarks>
/// A rehearsal or branch is addressed as a namespace of its own, so every namespace-scoped concern - event sequences,
/// constraints, observers, jobs and failed partitions - is kept apart from its origin without a second set of keys.
/// The scoped namespace is the namespace followed by the physical suffixes: '{namespace}~{rehearsal}' for a
/// rehearsal, '{namespace}~main~{branch}' for a branch of main and '{namespace}~{rehearsal}~{branch}' for a
/// branch of a rehearsal. 'Main' is a reserved rehearsal name, so the two forms can never be confused.
/// <para>
/// Where the event store data lives (<see cref="EventStoreNamespaceOf"/> and <see cref="EventStoreSuffixOf"/>): a
/// rehearsal has an event store database of its own, named like a namespace '{namespace}~{rehearsal}', and keeps its
/// collections and tables in it unsuffixed. A branch keeps its collections and tables in its origin's event store database
/// - the namespace's for a branch of main, the rehearsal's for a branch of a rehearsal - named with the branch's suffix.
/// Read models of both live in the namespace's read model database, named with <see cref="Suffix"/>, because overlaying
/// them on their origin's needs them side by side.
/// </para>
/// </remarks>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/> the rehearsal or branch belongs to.</param>
/// <param name="Rehearsal">The rehearsal, which is the origin of a branch of a rehearsal; null for main.</param>
/// <param name="Branch">The <see cref="BranchSuffix"/> of the branch, or <see cref="BranchSuffix.None"/> for a rehearsal.</param>
[GenerateSerializer]
[Alias("Cratis.Chronicle.Concepts.Branches.BranchScope")]
public record BranchScope(
    [Id(0)] EventStoreNamespaceName Namespace,
    [Id(1)] RehearsalName? Rehearsal,
    [Id(2)] BranchSuffix Branch)
{
    /// <summary>
    /// The segment naming main as the origin of a branch.
    /// </summary>
    public const string MainSegment = "main";

    /// <summary>
    /// Gets a value indicating whether the scope is a branch, of main or of a rehearsal.
    /// </summary>
    public bool IsBranch => !Branch.IsNone;

    /// <summary>
    /// Gets a value indicating whether the scope is a rehearsal.
    /// </summary>
    public bool IsRehearsal => !IsBranch;

    /// <summary>
    /// Gets the <see cref="BranchKind"/> of the scope.
    /// </summary>
    public BranchKind Kind => IsBranch ? BranchKind.Branch : BranchKind.Rehearsal;

    /// <summary>
    /// Gets the <see cref="BranchOrigin"/> of the scope: main for a rehearsal or a branch of main, otherwise the rehearsal.
    /// </summary>
    public BranchOrigin Origin => IsBranch ? BranchOrigin.From(Rehearsal) : BranchOrigin.Main;

    /// <summary>
    /// Gets the <see cref="BranchSuffix"/> the scope adds to the names of its read model containers and tombstones in the
    /// namespace's read model database: the rehearsal's for a rehearsal, the branch's for a branch of main, and both for a
    /// branch of a rehearsal.
    /// </summary>
    public BranchSuffix Suffix
    {
        get
        {
            if (!IsBranch)
            {
                return BranchSuffix.For(Rehearsal!);
            }

            return Rehearsal is null ? Branch : new($"{Rehearsal.Physical}{BranchSuffix.Separator}{Branch.Value}");
        }
    }

    /// <summary>
    /// Gets the namespace whose event store database holds the scope's event store data: the rehearsal's own for a
    /// rehearsal and a branch of it, the namespace's for a branch of main.
    /// </summary>
    public EventStoreNamespaceName EventStoreNamespace => IsBranch && Rehearsal is null
        ? Namespace
        : ForRehearsal(Namespace, Rehearsal!).ScopedNamespace;

    /// <summary>
    /// Gets the <see cref="BranchSuffix"/> the scope's collections and tables are named with in the event store database
    /// that holds them (<see cref="EventStoreNamespace"/>): none for a rehearsal, which has the database to itself, and the
    /// branch's own suffix for a branch.
    /// </summary>
    public BranchSuffix EventStoreSuffix => Branch;

    /// <summary>
    /// Gets the namespace the scope is addressed as.
    /// </summary>
    public EventStoreNamespaceName ScopedNamespace => IsBranch
        ? $"{Namespace.Value}{BranchSuffix.Separator}{Rehearsal?.Physical ?? MainSegment}{BranchSuffix.Separator}{Branch.Value}"
        : $"{Namespace.Value}{BranchSuffix.Separator}{Rehearsal!.Physical}";

    /// <summary>
    /// Gets the namespace the scope reads through to: the rehearsal for a branch of a rehearsal, otherwise the namespace itself.
    /// </summary>
    public EventStoreNamespaceName OriginNamespace => IsBranch && Rehearsal is not null
        ? ForRehearsal(Namespace, Rehearsal).ScopedNamespace
        : Namespace;

    /// <summary>
    /// Gets the namespaces the scope sees through, nearest first and main last.
    /// </summary>
    public IEnumerable<EventStoreNamespaceName> Path => IsBranch && Rehearsal is not null
        ? [OriginNamespace, Namespace]
        : [Namespace];

    /// <summary>
    /// Gets the scope of the origin, if the origin is a rehearsal.
    /// </summary>
    public BranchScope? OriginScope => IsBranch && Rehearsal is not null ? ForRehearsal(Namespace, Rehearsal) : null;

    /// <summary>
    /// Create the scope of a rehearsal.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the rehearsal belongs to.</param>
    /// <param name="rehearsal">The <see cref="RehearsalName"/>.</param>
    /// <returns>The <see cref="BranchScope"/>.</returns>
    public static BranchScope ForRehearsal(EventStoreNamespaceName @namespace, RehearsalName rehearsal) =>
        new(EnsureNamespace(@namespace), new RehearsalName(RehearsalName.EnsureValid(rehearsal).Physical), BranchSuffix.None);

    /// <summary>
    /// Create the scope of a branch.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the branch belongs to.</param>
    /// <param name="origin">The <see cref="BranchOrigin"/> of the branch.</param>
    /// <param name="id">The <see cref="BranchId"/> of the branch.</param>
    /// <returns>The <see cref="BranchScope"/>.</returns>
    public static BranchScope ForBranch(EventStoreNamespaceName @namespace, BranchOrigin origin, BranchId id) =>
        new(
            EnsureNamespace(@namespace),
            origin.IsMain ? null : new RehearsalName(RehearsalName.EnsureValid(origin.Rehearsal!).Physical),
            BranchSuffix.For(id));

    /// <summary>
    /// Create the scope of an entry in the branch catalog.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the entry belongs to.</param>
    /// <param name="branch">The <see cref="BranchDescriptor"/>.</param>
    /// <returns>The <see cref="BranchScope"/>.</returns>
    public static BranchScope For(EventStoreNamespaceName @namespace, BranchDescriptor branch) => branch.IsRehearsal
        ? ForRehearsal(@namespace, new RehearsalName(branch.Name.Value))
        : ForBranch(@namespace, branch.Origin, branch.Id);

    /// <summary>
    /// Check whether a namespace name addresses a rehearsal or a branch, valid or not.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to check.</param>
    /// <returns>True if the name carries the separator.</returns>
    public static bool IsScoped(EventStoreNamespaceName @namespace) =>
        @namespace?.Value?.Contains(BranchSuffix.Separator) == true;

    /// <summary>
    /// Try to read the scope a namespace name addresses.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to read.</param>
    /// <param name="scope">The <see cref="BranchScope"/> when the name addresses a valid rehearsal or branch.</param>
    /// <returns>True if the name addresses a valid rehearsal or branch; false for main and for a malformed name.</returns>
    public static bool TryParse(EventStoreNamespaceName @namespace, [NotNullWhen(true)] out BranchScope? scope)
    {
        scope = null;
        if (!IsScoped(@namespace))
        {
            return false;
        }

        var segments = @namespace.Value.Split(BranchSuffix.Separator);
        if (segments[0].Length == 0 || segments.Length is < 2 or > 3)
        {
            return false;
        }

        var origin = segments[1];
        if (segments.Length == 2)
        {
            if (!IsPhysicalRehearsal(origin))
            {
                return false;
            }

            scope = new(segments[0], new RehearsalName(origin), BranchSuffix.None);
            return true;
        }

        if (!IsBranchSuffix(segments[2]) || (origin != MainSegment && !IsPhysicalRehearsal(origin)))
        {
            return false;
        }

        scope = new(segments[0], origin == MainSegment ? null : new RehearsalName(origin), new BranchSuffix(segments[2]));
        return true;
    }

    /// <summary>
    /// Read the scope a namespace name addresses.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to read.</param>
    /// <returns>The <see cref="BranchScope"/>, or null for main.</returns>
    /// <exception cref="InvalidBranchScope">The name carries the separator but addresses no valid rehearsal or branch.</exception>
    public static BranchScope? FromNamespace(EventStoreNamespaceName @namespace)
    {
        if (!IsScoped(@namespace))
        {
            return null;
        }

        return TryParse(@namespace, out var scope) ? scope : throw new InvalidBranchScope(@namespace);
    }

    /// <summary>
    /// Get the rehearsal an event in a namespace belongs to: the rehearsal itself, or the rehearsal a branch was started from.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> the event lives in.</param>
    /// <returns>The lowercased <see cref="RehearsalName"/>, or null for main and a branch of main.</returns>
    public static RehearsalName? RehearsalOf(EventStoreNamespaceName @namespace) =>
        TryParse(@namespace, out var scope) ? scope.Rehearsal : null;

    /// <summary>
    /// Get the namespace whose encryption keys protect the values of a namespace: the namespace a rehearsal or branch
    /// belongs to, otherwise the namespace itself.
    /// </summary>
    /// <remarks>
    /// A rehearsal or branch reads its origin's events and read models, which are protected with the namespace's keys, and
    /// a subject is the same person in all of them. Sharing the keys lets the copies be read, and erasing a subject's key
    /// in the namespace removes access everywhere: in its events, its read models and every copy a rehearsal or branch keeps.
    /// </remarks>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <returns>The <see cref="EventStoreNamespaceName"/> the keys belong to.</returns>
    public static EventStoreNamespaceName KeysNamespaceOf(EventStoreNamespaceName @namespace) =>
        TryParse(@namespace, out var scope) ? scope.Namespace : @namespace;

    /// <summary>
    /// Get the namespace whose event store database holds the event store data of a namespace (<see cref="EventStoreNamespace"/>).
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <returns>
    /// The namespace itself for main and for a rehearsal, which has an event store database of its own; the rehearsal for a
    /// branch of a rehearsal; the namespace the branch belongs to for a branch of main.
    /// </returns>
    public static EventStoreNamespaceName EventStoreNamespaceOf(EventStoreNamespaceName @namespace) =>
        TryParse(@namespace, out var scope) ? scope.EventStoreNamespace : @namespace;

    /// <summary>
    /// Get the suffix the event store collections and tables of a namespace are named with (<see cref="EventStoreSuffix"/>).
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <returns>The <see cref="BranchSuffix"/> of a branch; <see cref="BranchSuffix.None"/> for main and for a rehearsal.</returns>
    public static BranchSuffix EventStoreSuffixOf(EventStoreNamespaceName @namespace) =>
        TryParse(@namespace, out var scope) ? scope.EventStoreSuffix : BranchSuffix.None;

    /// <summary>
    /// Get the namespace a rehearsal or branch belongs to, otherwise the namespace itself. Its read model database holds
    /// the read models of the rehearsal or branch, and its branch catalog the entry for it.
    /// </summary>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/>, possibly addressing a rehearsal or branch.</param>
    /// <returns>The <see cref="EventStoreNamespaceName"/> the rehearsal or branch belongs to.</returns>
    public static EventStoreNamespaceName NamespaceOf(EventStoreNamespaceName @namespace) =>
        TryParse(@namespace, out var scope) ? scope.Namespace : @namespace;

    /// <summary>
    /// Check whether the scope is the one an entry in the branch catalog describes.
    /// </summary>
    /// <param name="branch">The <see cref="BranchDescriptor"/> to compare with.</param>
    /// <returns>True if the entry is this rehearsal or branch.</returns>
    public bool Describes(BranchDescriptor branch) =>
        branch.Kind == Kind &&
        branch.Suffix == Suffix &&
        (branch.IsRehearsal || branch.Origin.IsMain == Rehearsal is null) &&
        (branch.IsRehearsal || Rehearsal is null || string.Equals(branch.Origin.Value, Rehearsal.Value, StringComparison.OrdinalIgnoreCase));

    /// <inheritdoc/>
    public override string ToString() => ScopedNamespace.Value;

    static EventStoreNamespaceName EnsureNamespace(EventStoreNamespaceName @namespace) =>
        string.IsNullOrEmpty(@namespace?.Value) || IsScoped(@namespace)
            ? throw new InvalidBranchScope(@namespace ?? EventStoreNamespaceName.NotSet)
            : @namespace;

    static bool IsPhysicalRehearsal(string value) =>
        value != MainSegment &&
        RehearsalName.IsValid(value) &&
        string.Equals(value, value.ToLowerInvariant(), StringComparison.Ordinal);

    static bool IsBranchSuffix(string value) =>
        value.Length == BranchSuffix.BranchLength &&
        value.All(c => c is (>= 'a' and <= 'z') or (>= '2' and <= '7'));
}
