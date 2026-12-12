// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Branches;

/// <summary>
/// The event that occurs when the application registered a rehearsal, or changed its merge setting.
/// </summary>
/// <param name="Rehearsal">The <see cref="RehearsalName"/>.</param>
/// <param name="AllowMerge">Whether the rehearsal may be merged into main.</param>
[EventType, AllEventStores]
public record RehearsalRegistered(RehearsalName Rehearsal, bool AllowMerge);
