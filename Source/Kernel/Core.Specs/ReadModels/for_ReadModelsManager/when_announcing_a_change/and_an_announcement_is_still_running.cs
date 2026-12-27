// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_an_announcement_is_still_running : given.a_registered_read_model
{
    readonly TaskCompletionSource<IEnumerable<UnansweredAnnouncement>> _answer = new();
    int _announcementsWhileRunning;
    int _startedWhileRunning;

    async Task Establish()
    {
        _manager.AnnouncementWait = TimeSpan.FromMilliseconds(10);
        _announcer.Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>()).Returns(_answer.Task);
        await _manager.Register([_moved]);
    }

    async Task Because()
    {
        await _manager.Register([_moved with { }]);
        await _silo.TimerRegistry.FireAllAsync();
        _announcementsWhileRunning = Announcements;
        _startedWhileRunning = StartedReplays;
        _answer.SetResult([]);
        await TickUntilNothingIsPending();
    }

    [Fact] void should_not_start_another_beside_it() => _announcementsWhileRunning.ShouldEqual(1);
    [Fact] void should_not_start_the_replays_while_it_runs() => _startedWhileRunning.ShouldEqual(0);
    [Fact] void should_not_announce_it_again_when_it_is_answered() => Announcements.ShouldEqual(1);
    [Fact] void should_start_the_replays_once_it_is_answered() => StartedReplays.ShouldEqual(1);
    [Fact] void should_stop_the_timer() => _silo.TimerRegistry.NumberOfActiveTimers.ShouldEqual(0);
}
