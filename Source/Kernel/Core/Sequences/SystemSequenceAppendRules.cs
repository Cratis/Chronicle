// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Text;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Observation.Reactors.Kernel;
using Cratis.Chronicle.Security;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Defines client write restrictions independently of the event store's registered schemas.
/// </summary>
/// <remarks>
/// SQL Server requires an accent-sensitive collation for event sequence identifiers.
/// </remarks>
internal static class SystemSequenceAppendRules
{
    /// <summary>
    /// The message returned when a client-directed append is refused.
    /// </summary>
    public const string Refusal = "Clients may not append server-owned event types to the system event sequence.";

    /// <summary>
    /// The message returned when a client attempts to revise a server-owned event on the system sequence.
    /// </summary>
    public const string RevisionRefusal = "Clients may not revise server-owned events on the system event sequence.";

    /// <summary>
    /// The message returned when a client attempts to register a server-owned event type.
    /// </summary>
    public const string RegistrationRefusal = "Clients may not register server-owned event types.";

    static readonly (FrozenSet<string> System, FrozenSet<string> Ordinary) _protectedIds = LoadProtectedIds();

    /// <summary>
    /// Identifies the code-defined types eligible for kernel registration.
    /// </summary>
    /// <param name="type">The discovered type.</param>
    /// <returns>Whether it is an event type defined by the kernel.</returns>
    public static bool IsKernelEventType(Type type) => type.Assembly == typeof(SystemSequenceAppendRules).Assembly && type.IsEventType();

    /// <summary>
    /// Identifies the system sequence across supported storage identifier comparisons.
    /// </summary>
    /// <param name="sequence">The destination.</param>
    /// <returns>Whether it denotes the system sequence.</returns>
    public static bool IsSystem(EventSequenceId? sequence) =>
        sequence?.Value is { } id && StringComparer.OrdinalIgnoreCase.Equals(IdentifierKey(id), EventSequenceId.System.Value);

    /// <summary>
    /// Determines whether a client append to a destination must be refused.
    /// </summary>
    /// <param name="store">The target event store.</param>
    /// <param name="sequence">The destination.</param>
    /// <param name="id">The event type identifier.</param>
    /// <returns>Whether the write is reserved for the kernel.</returns>
    public static bool Refuses(EventStoreName? store, EventSequenceId? sequence, string? id) => IsSystem(sequence) && IsServerOwned(store, id);

    /// <summary>
    /// Determines whether the event type identifier is reserved for the kernel in the target store.
    /// </summary>
    /// <param name="store">The target event store.</param>
    /// <param name="id">The event type identifier.</param>
    /// <returns>Whether the kernel owns the identifier in that store.</returns>
    public static bool IsServerOwned(EventStoreName? store, string? id) => id is not null && ProtectedIds(store).Contains(IdentifierKey(id));

    static FrozenSet<string> ProtectedIds(EventStoreName? store) =>
        SystemStoreAccess.IsSystem(store?.Value is { } name ? IdentifierKey(name) : null) ? _protectedIds.System : _protectedIds.Ordinary;

    static (FrozenSet<string> System, FrozenSet<string> Ordinary) LoadProtectedIds()
    {
        var types = typeof(SystemSequenceAppendRules).Assembly.GetTypes();
        var kernelTypes = types.Where(IsKernelEventType).ToArray();
        var registeredInOrdinaryStores = kernelTypes.Where(type => type.IsForAllEventStores()).Select(type => type.GetEventType());
        var handledInOrdinaryStores = types
            .Where(type => !type.IsAbstract && type.IsClass && typeof(IReactor).IsAssignableFrom(type) && !type.IsSystemEventStoreOnly())
            .SelectMany(type => type.GetEventTypes());

        return (FreezeIds(kernelTypes.Select(type => type.GetEventType())), FreezeIds(registeredInOrdinaryStores.Concat(handledInOrdinaryStores)));
    }

    static FrozenSet<string> FreezeIds(IEnumerable<Concepts.Events.EventType> types) => types
        .Select(type => IdentifierKey(type.Id.Value))
        .ToFrozenSet(StringComparer.OrdinalIgnoreCase);

    static string IdentifierKey(string value) => value.Normalize(NormalizationForm.FormKC).Trim();
}
