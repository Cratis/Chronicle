// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;

namespace Cratis.Chronicle.Testing.EventSequences.for_EventScenario;

/// <summary>
/// A trial ran out.
/// </summary>
/// <param name="EndedAt">When it ended.</param>
[EventType]
public record TrialEnded(string EndedAt);
