// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents a rebuild that is still owed and why it could not be started.
/// </summary>
/// <param name="Namespace">The namespace, or null when the namespaces could not be listed.</param>
/// <param name="EventSequenceId">The event sequence, or null when the event sequences could not be determined.</param>
/// <param name="Constraint">The constraint, or null when the failure concerns every owed constraint.</param>
/// <param name="Reason">Why no rebuild was started. It stays the same for as long as the cause does.</param>
public record ConstraintReindexShortfall(
    EventStoreNamespaceName? Namespace,
    EventSequenceId? EventSequenceId,
    ConstraintName? Constraint,
    string Reason);
