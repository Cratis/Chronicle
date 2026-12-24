// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.ScheduledAppends;
using Cratis.Chronicle.Storage.ScheduledAppends;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_with_schedules;

public class and_the_schedules_cannot_be_read_back : given.an_append_with_schedules_whose_acknowledgment_is_lost
{
    public enum ReadBack
    {
        FindsNothing = 0,
        Fails = 1,
        NeverCompletes = 2
    }

    [Theory]
    [InlineData(ReadBack.FindsNothing)]
    [InlineData(ReadBack.Fails)]
    [InlineData(ReadBack.NeverCompletes)]
    async Task should_keep_the_append_successful_and_say_every_outcome_is_unknown(ReadBack readBack)
    {
        _scheduleReads.Get(Arg.Any<string>(), Arg.Any<string>()).Returns(_ => readBack switch
        {
            ReadBack.FindsNothing => Task.FromResult<ScheduledAppend?>(null),
            ReadBack.Fails => throw new given.SimulatedStorageError(),
            _ => new TaskCompletionSource<ScheduledAppend?>().Task
        });

        _result = await AppendAndLoseTheAcknowledgment(CorrelationId.New(), Schedule(FirstKey), Schedule(SecondKey));

        _result.IsSuccess.ShouldBeTrue();
        _result.Schedules.Select(schedule => schedule.Status).ToArray()
            .ShouldEqual([ScheduleAppendStatus.OutcomeUnknown, ScheduleAppendStatus.OutcomeUnknown]);
    }
}
