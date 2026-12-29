// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Storage.EventSequences;
using Cratis.Chronicle.Storage.ScheduledAppends;
using Cratis.Chronicle.Storage.Sql.EventStores.ScheduledAppends;
using Cratis.Monads;

namespace Cratis.Chronicle.Storage.Sql.EventStores.Namespaces.EventSequences;

public partial class EventSequenceStorage
{
    /// <inheritdoc/>
    public async Task<Result<AppendedWithSchedules, AppendWithSchedulesFailure>> AppendManyWithSchedules(
        IEnumerable<EventToAppendToStorage> events,
        IReadOnlyList<ScheduledAppend> schedules)
    {
        var results = new List<ScheduleResult>();
        var delivering = new List<string>();
        var appended = await AppendBatch(events, false, async context =>
        {
            // The execution strategy can run this again after a transient failure.
            results.Clear();
            delivering.Clear();
            foreach (var schedule in schedules)
            {
                var result = await ScheduledAppendsStorage<EventSequenceDbContext>.ScheduleWithin(context, schedule);
                if (result.Outcome == ScheduleOutcome.Delivering)
                {
                    delivering.Add(schedule.Key);
                }

                results.Add(result);
            }

            return delivering.Count == 0;
        });

        if (appended.TryGetResult(out var committed))
        {
            return Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Success(new(committed, results));
        }

        return delivering.Count > 0
            ? Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(new SchedulesDelivering(delivering))
            : Result<AppendedWithSchedules, AppendWithSchedulesFailure>.Failed(appended.GetError().AsT0);
    }
}
