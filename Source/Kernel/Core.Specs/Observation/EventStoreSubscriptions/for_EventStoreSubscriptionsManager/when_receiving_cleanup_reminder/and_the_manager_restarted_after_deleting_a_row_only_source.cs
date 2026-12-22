// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_cleanup_reminder;

public class and_the_manager_restarted_after_deleting_a_row_only_source : given.a_pending_row_only_source_cleanup
{
    EventStoreSubscriptionsManager _reactivated;
    bool _wasPublishedAtRestart;

    async Task Establish()
    {
        _wasPublishedAtRestart = await _history.Store.Get(_definition.Identifier) is not null;
        _reactivated = await Reactivate();
    }

    Task Because() => TickCleanup(_reactivated);

    [Fact] void should_have_deleted_the_row_before_cleaning_up() => _wasPublishedAtRestart.ShouldBeFalse();
    [Fact] void should_unsubscribe_the_former_sources_observer() => _installation.IsSubscribed.ShouldBeFalse();
    [Fact] async Task should_unregister_the_cleanup_reminder() => (await _reactivated.GetReminder(CleanupReminder)).ShouldBeNull();
}
