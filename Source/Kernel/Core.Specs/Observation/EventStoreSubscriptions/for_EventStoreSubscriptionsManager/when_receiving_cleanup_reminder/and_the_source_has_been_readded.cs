// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_cleanup_reminder;

public class and_the_source_has_been_readded : given.a_pending_row_only_source_cleanup
{
    SubscriptionInstallationId _replacement;

    void Establish()
    {
        _history.Commit(_definition);
        _replacement = SubscriptionInstallationId.New();
        _installation = _installation with { InstallationId = _replacement };
    }

    Task Because() => TickCleanup(_manager);

    [Fact] void should_leave_the_readded_installation_in_place() => _installation.InstallationId.ShouldEqual(_replacement);
    [Fact] async Task should_unregister_the_obsolete_cleanup_reminder() => (await _manager.GetReminder(CleanupReminder)).ShouldBeNull();
}
