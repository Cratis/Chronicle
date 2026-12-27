// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.EventSequences;

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// Details of an explicitly declared reactor or reducer rename.
/// </summary>
/// <param name="EventSequenceId">The former observer's event sequence.</param>
/// <param name="Progress">The former observer's recorded progress, or null when none is recorded in this namespace.</param>
/// <param name="Subscription">The confirmed subscription status of the former observer.</param>
/// <param name="StartPolicy">The policy for choosing the new observer's position.</param>
public record DeclaredRename(
    EventSequenceId EventSequenceId,
    FormerObserverProgress? Progress,
    FormerObserverSubscription Subscription,
    ObserverStartPolicy StartPolicy);
