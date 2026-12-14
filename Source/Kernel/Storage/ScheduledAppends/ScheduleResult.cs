// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Storage.ScheduledAppends;

/// <summary>
/// The result of storing a schedule.
/// </summary>
/// <param name="Outcome">The outcome.</param>
/// <param name="Revision">The revision now stored for the key.</param>
public record ScheduleResult(ScheduleOutcome Outcome, long Revision);
