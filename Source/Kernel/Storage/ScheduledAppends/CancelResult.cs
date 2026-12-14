// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The result of cancelling a schedule.
/// </summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="State">The state the schedule is in, when there is one.</param>
public record CancelResult(CancelOutcome Outcome, ScheduledAppendState? State);
