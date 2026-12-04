// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Collections.Frozen;
using System.Text;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Sequences;

/// <summary>
/// Defines client write restrictions independently of the event store's registered schemas.
/// </summary>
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

    static readonly FrozenSet<string> _kernelIds = typeof(SystemSequenceAppendRules).Assembly.GetTypes()
        .Where(IsKernelEventType)
        .Select(type => type.GetEventType().Id.Value)
        .ToFrozenSet(StringComparer.Ordinal);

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
        string.Equals(sequence?.Value?.Normalize(NormalizationForm.FormKC).Trim(), EventSequenceId.System.Value, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Determines whether a client append to a destination must be refused.
    /// </summary>
    /// <param name="sequence">The destination.</param>
    /// <param name="id">The event type identifier.</param>
    /// <returns>Whether the write is reserved for the kernel.</returns>
    public static bool Refuses(EventSequenceId? sequence, string? id) => IsSystem(sequence) && IsServerOwned(id);

    /// <summary>
    /// Identifies a server-owned type, regardless of generation or store registration.
    /// </summary>
    /// <param name="id">The event type identifier.</param>
    /// <returns>Whether the kernel owns the identifier.</returns>
    public static bool IsServerOwned(string? id) => id is not null && _kernelIds.Contains(id);
}
