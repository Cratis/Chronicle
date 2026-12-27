// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.Observation;

namespace Cratis.Chronicle.Discovery;

/// <summary>
/// The recorded progress of the former observer in the namespace being registered.
/// </summary>
/// <param name="NextEventSequenceNumber">The next position the former observer would observe.</param>
/// <param name="TailEventSequenceNumber">The last tail position recorded by the former observer.</param>
/// <param name="HandledEventCount">The approximate number of events through the last handled position, not the number matching its event types.</param>
/// <param name="RunningState">The recorded running state of the former observer.</param>
public record FormerObserverProgress(
    EventSequenceNumber NextEventSequenceNumber,
    EventSequenceNumber TailEventSequenceNumber,
    ulong HandledEventCount,
    ObserverRunningState RunningState);
