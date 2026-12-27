// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_the_manager_is_otherwise_idle : Specification
{
    [Fact] void should_keep_the_manager_active_while_a_change_is_pending() => ReadModelsManager.AnnouncementTimerOptions.KeepAlive.ShouldBeTrue();
    [Fact] void should_not_interleave_the_announcement() => ReadModelsManager.AnnouncementTimerOptions.Interleave.ShouldBeFalse();
    [Fact] void should_announce_every_five_seconds() => ReadModelsManager.AnnouncementTimerOptions.Period.ShouldEqual(TimeSpan.FromSeconds(5));
}
