// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_it_changes_again_while_an_announcement_is_running : given.a_registered_read_model
{
    readonly TaskCompletionSource<IEnumerable<UnansweredAnnouncement>> _firstAnswer = new();
    int _announcementsWhileRunning;

    async Task Establish()
    {
        _manager.AnnouncementWait = TimeSpan.FromMilliseconds(10);
        _announcer.Announce(Arg.Any<EventStoreName>(), Arg.Any<IEnumerable<ReadModelIdentifier>>())
            .Returns(_firstAnswer.Task, Task.FromResult<IEnumerable<UnansweredAnnouncement>>([]));
        await _manager.Register([_moved]);
        await _manager.Register([_moved with { DisplayName = "Order overview" }]);
        _announcementsWhileRunning = Announcements;
        _order.Clear();
    }

    async Task Because()
    {
        _firstAnswer.SetResult([]);
        await TickUntilNothingIsPending();
    }

    [Fact] void should_not_announce_the_newer_definition_beside_the_running_one() => _announcementsWhileRunning.ShouldEqual(1);
    [Fact] void should_start_the_replays_once_after_the_newer_definition_is_announced() => _order.ShouldEqual(["announce", "start"]);
    [Fact] void should_request_the_replays_once() => _sinkChangeReplays.ReceivedWithAnyArgs(1).Request(default!, default!);
}
