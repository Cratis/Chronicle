// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.Jobs;

/// <summary>
/// The time a job step spent per stage.
/// </summary>
/// <param name="ReadMilliseconds">Time spent reading and converting pages from storage.</param>
/// <param name="DeliverMilliseconds">Time spent on everything else in the loop: filtering, delivery and settling.</param>
/// <param name="Pages">Number of pages read.</param>
/// <param name="Events">Number of events read.</param>
internal record CatchUpStageTotals(double ReadMilliseconds, double DeliverMilliseconds, int Pages, long Events);
