// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Storage.Events.Constraints;

/// <summary>
/// Represents the index a constraint has for one event sequence in one namespace.
/// </summary>
/// <param name="Namespace">The <see cref="EventStoreNamespaceName"/> the event sequence is in.</param>
/// <param name="EventSequenceId">The <see cref="EventSequenceId"/> the index is for.</param>
/// <param name="Constraint">The <see cref="ConstraintName"/> of the constraint.</param>
public record ConstraintIndexTarget(EventStoreNamespaceName Namespace, EventSequenceId EventSequenceId, ConstraintName Constraint);
