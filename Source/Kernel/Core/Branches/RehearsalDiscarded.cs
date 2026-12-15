// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when the rehearsal and its storage have been discarded.
/// </summary>
/// <param name="Rehearsal">The <see cref="RehearsalName"/>.</param>
[EventType, AllEventStores]
public record RehearsalDiscarded(RehearsalName Rehearsal);
