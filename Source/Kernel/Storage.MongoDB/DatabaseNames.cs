// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Buffers;
using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.EventStores;
using Cratis.Chronicle.ProtectedValues;

namespace Cratis.Chronicle.Storage.MongoDB;

/// <summary>
/// Represents the rules by which Chronicle names the MongoDB databases it stores its data in.
/// </summary>
/// <remarks>
/// This is the one place the naming is decided. Anything resolving a Chronicle database — inside the kernel or
/// outside it — must go through here rather than composing the name again, since a second copy of the rule is
/// free to drift and a database name that does not match is not an error but an empty result.
/// </remarks>
public static class DatabaseNames
{
    /// <summary>
    /// The name the System event store's databases were named by before <see cref="Configuration.Storage.SystemDatabaseName"/>
    /// existed: the event store name itself.
    /// </summary>
    public const string LegacySystemDatabaseName = "System";

    /// <summary>
    /// The maximum length, in bytes, MongoDB allows for a database name.
    /// </summary>
    const int MaximumLengthInBytes = 63;

    /// <summary>
    /// The reserved physical name space that real event stores, namespaces and prefixes cannot alias.
    /// </summary>
    const string ReservedPhysicalMarker = "!chronicle-encrypted!";

    /// <summary>
    /// The characters MongoDB does not allow in a database name.
    /// </summary>
    static readonly SearchValues<char> _invalidCharacters = SearchValues.Create(['/', '\\', '.', ' ', '"', '$', '*', '<', '>', ':', '|', '?', '\0']);

    /// <summary>
    /// Prepend the configured prefix and validate the complete database name.
    /// </summary>
    /// <param name="databaseName">The unprefixed database name.</param>
    /// <param name="prefix">The prefix, or empty to preserve the database name.</param>
    /// <returns>The validated database name.</returns>
    public static string WithPrefix(string databaseName, string prefix = "") =>
        Validated($"{prefix}{databaseName}", new EventStoreName(databaseName), null);

    /// <summary>
    /// Get the name of the database holding an event store's cross-namespace state.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to get the database name for.</param>
    /// <param name="prefix">The prefix, or empty to preserve the database name.</param>
    /// <param name="systemDatabaseName">The name the System event store's databases are named by.</param>
    /// <returns>The database name.</returns>
    public static string ForEventStore(EventStoreName eventStore, string prefix = "", string systemDatabaseName = Configuration.Storage.DefaultSystemDatabaseName) =>
        Validated($"{prefix}{NameFor(eventStore, systemDatabaseName, prefix)}+es", eventStore, null);

    /// <summary>
    /// Get the name of the database holding the event sequences of a namespace within an event store.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to get the database name for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to get the database name for.</param>
    /// <param name="prefix">The prefix, or empty to preserve the database name.</param>
    /// <param name="systemDatabaseName">The name the System event store's databases are named by.</param>
    /// <returns>The database name.</returns>
    /// <remarks>
    /// A rehearsal has a database of its own, '{store}+es+{namespace}~{rehearsal}', which must fit MongoDB's limit like any
    /// other. A branch has none: its name resolves to the database of its origin - the namespace's for a branch of main,
    /// the rehearsal's for a branch of a rehearsal - where its collections carry its suffix (<see cref="BranchCollectionNames"/>).
    /// </remarks>
    public static string ForEventStoreNamespace(EventStoreName eventStore, EventStoreNamespaceName @namespace, string prefix = "", string systemDatabaseName = Configuration.Storage.DefaultSystemDatabaseName)
    {
        var storageNamespace = BranchScope.EventStoreNamespaceOf(@namespace);
        return ForPhysicalEventStoreNamespace(eventStore, storageNamespace, prefix, systemDatabaseName);
    }

    /// <summary>
    /// Get the name of the database read models of a namespace within an event store are materialized into.
    /// </summary>
    /// <param name="eventStore">The <see cref="EventStoreName"/> to get the database name for.</param>
    /// <param name="namespace">The <see cref="EventStoreNamespaceName"/> to get the database name for.</param>
    /// <param name="prefix">The prefix, or empty to preserve the database name.</param>
    /// <param name="systemDatabaseName">The name the System event store's databases are named by.</param>
    /// <returns>The database name.</returns>
    /// <exception cref="InvalidDatabaseName">The name resolves to a database that is reserved.</exception>
    /// <remarks>
    /// Unlike the event sequence databases, the default namespace is not suffixed — its read models live in the
    /// bare event store name. A reader that suffixes unconditionally therefore resolves a database that simply
    /// does not exist for the default namespace, and reads come back empty rather than failing.
    /// </remarks>
    public static string ForReadModels(EventStoreName eventStore, EventStoreNamespaceName @namespace, string prefix = "", string systemDatabaseName = Configuration.Storage.DefaultSystemDatabaseName)
    {
        var name = NameFor(eventStore, systemDatabaseName, prefix);
        if (@namespace != EventStoreNamespaceName.Default && string.Equals(@namespace.Value, "es", StringComparison.OrdinalIgnoreCase))
        {
            // The read models of a namespace named like this would be stored in the event store database itself.
            throw new InvalidDatabaseName($"{prefix}{name}+{@namespace}", "the namespace name is reserved", eventStore, @namespace.Value);
        }

        var databaseName = @namespace == EventStoreNamespaceName.Default ? $"{prefix}{name}" : $"{prefix}{name}+{@namespace}";
        if (IsClusterDatabaseName(databaseName, prefix))
        {
            throw new InvalidDatabaseName(databaseName, "the name is reserved", eventStore, @namespace.Value);
        }

        return Validated(databaseName, eventStore, @namespace);
    }

    /// <summary>
    /// Get the event store a name found in place of the event store name in a database name stands for.
    /// </summary>
    /// <param name="name">The name as it appears in the database name.</param>
    /// <param name="systemDatabaseName">The name the System event store's databases are named by.</param>
    /// <returns>The <see cref="EventStoreName"/>.</returns>
    public static EventStoreName EventStoreFor(string name, string systemDatabaseName = Configuration.Storage.DefaultSystemDatabaseName) =>
        string.Equals(name, systemDatabaseName, StringComparison.OrdinalIgnoreCase) ? EventStoreName.System : new EventStoreName(name);

    /// <summary>Composes the database name without re-parsing an already physical namespace as a logical scope.</summary>
    /// <param name="eventStore">The logical event store.</param>
    /// <param name="physicalNamespace">The namespace segment for the physical database.</param>
    /// <param name="prefix">The configured database prefix.</param>
    /// <param name="systemDatabaseName">The physical system store name.</param>
    /// <returns>The validated database name.</returns>
    internal static string ForPhysicalEventStoreNamespace(EventStoreName eventStore, EventStoreNamespaceName physicalNamespace, string prefix, string systemDatabaseName) =>
        Validated($"{prefix}{NameFor(eventStore, systemDatabaseName, prefix)}+es+{physicalNamespace}", eventStore, physicalNamespace);

    /// <summary>Checks space for a branch of the longest possible rehearsal.</summary>
    /// <param name="databaseName">The full proposed database name of the base.</param>
    /// <returns>Whether the longest scope suffix would fit.</returns>
    internal static bool FitsScopeSuffix(string databaseName) => Encoding.UTF8.GetByteCount(databaseName) +
        2 + RehearsalName.MaximumLength + BranchSuffix.BranchLength <= MaximumLengthInBytes;

    /// <summary>Gets the physical namespace segment of the database that holds the logical namespace's events.</summary>
    /// <param name="logical">The logical namespace or scope.</param>
    /// <param name="physicalScope">The optional pinned or current physical scope.</param>
    /// <returns>The namespace segment before composing the database name.</returns>
    internal static EventStoreNamespaceName PhysicalEventStoreNamespace(EventStoreNamespaceName logical, string? physicalScope)
    {
        if (physicalScope is null) return BranchScope.EventStoreNamespaceOf(logical);
        if (!BranchScope.TryParse(logical, out var scope) || !scope.IsBranch) return new(physicalScope);
        var collectionSuffixLength = scope.ScopedNamespace.Value.Length - scope.EventStoreNamespace.Value.Length;
        return new(physicalScope[..^collectionSuffixLength]);
    }

    static bool IsClusterDatabaseName(string databaseName, string prefix) =>
        databaseName.Length == prefix.Length + WellKnownDatabaseNames.Chronicle.Length &&
        databaseName.StartsWith(prefix, StringComparison.Ordinal) &&
        databaseName.EndsWith(WellKnownDatabaseNames.Chronicle, StringComparison.OrdinalIgnoreCase);

    static string NameFor(EventStoreName eventStore, string systemDatabaseName, string prefix)
    {
        if (string.Equals(eventStore.Value, EventStoreName.System.Value, StringComparison.OrdinalIgnoreCase))
        {
            return systemDatabaseName;
        }

        if (string.Equals(eventStore.Value, systemDatabaseName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDatabaseName(eventStore.Value, "the name is reserved for the System event store's databases", eventStore, null);
        }

        if (ReservedEventStoreNames.IsReserved(eventStore.Value, systemDatabaseName, prefix))
        {
            throw new InvalidDatabaseName(eventStore.Value, "the name is reserved", eventStore, null);
        }

        return eventStore.Value;
    }

    static string Validated(string databaseName, EventStoreName eventStore, EventStoreNamespaceName? @namespace)
    {
        if (eventStore == EncryptedValueKeyIdentifiers.GlobalEventStore)
        {
            databaseName = databaseName.Replace(EncryptedValueKeyIdentifiers.GlobalEventStore.Value, ReservedPhysicalMarker, StringComparison.Ordinal);
        }
        else if (databaseName.Contains(ReservedPhysicalMarker, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidDatabaseName(databaseName, "it uses the physical name space reserved for confidentiality keys", eventStore, @namespace?.Value);
        }

        if (ReservedEventStoreNames.IsInternalDatabaseName(databaseName))
        {
            throw new InvalidDatabaseName(databaseName, "the name is reserved", eventStore, @namespace?.Value);
        }

        var reason = GetInvalidReason(databaseName);
        if (reason is not null)
        {
            throw new InvalidDatabaseName(databaseName, reason, eventStore, @namespace?.Value);
        }

        return databaseName;
    }

    static string? GetInvalidReason(string databaseName)
    {
        if (string.IsNullOrEmpty(databaseName))
        {
            return "a database name cannot be empty";
        }

        var invalidCharacter = databaseName.AsSpan().IndexOfAny(_invalidCharacters);
        if (invalidCharacter >= 0)
        {
            return $"it contains '{Describe(databaseName[invalidCharacter])}' at position {invalidCharacter}, which MongoDB does not allow in a database name (neither are / \\ . \" $ * < > : | ? or the null character)";
        }

        var length = Encoding.UTF8.GetByteCount(databaseName);
        return length > MaximumLengthInBytes
            ? $"it is {length} bytes long and MongoDB allows at most {MaximumLengthInBytes}"
            : null;
    }

    static string Describe(char character) => character switch
    {
        ' ' => "a space",
        '\0' => "a null character",
        _ => character.ToString()
    };
}
