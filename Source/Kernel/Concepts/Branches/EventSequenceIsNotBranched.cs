// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.EventSequences;

namespace Cratis.Chronicle.Concepts.Branches;

/// <summary>
/// The exception that is thrown when appending to an event sequence that stays on main, such as the outbox or an inbox,
/// from a rehearsal or a branch.
/// </summary>
/// <param name="eventSequenceId">The <see cref="EventSequenceId"/>.</param>
/// <param name="scope">The <see cref="BranchScope"/> the append came from.</param>
public class EventSequenceIsNotBranched(EventSequenceId eventSequenceId, BranchScope scope)
    : Exception($"Event sequence '{eventSequenceId}' exchanges events between event stores and stays on main. It cannot be appended to from '{scope}'.");
