// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Observation.EventStoreSubscriptions;
using Cratis.Chronicle.Releases;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_EventStoreSubscriptionsManager.when_receiving_subscription_reminder;

public class and_an_uncommitted_row_is_committed_before_its_removal : given.a_manager_reading_durable_records
{
    async Task Establish()
    {
        _releases = Substitute.For<IClusterReleases>();
        _releases.Summarize().Returns(MixedReleases);
        await CreateManager();
        await _manager.Add(Definition());
        _releases.Summarize().Returns(AtFloor);

        // The row is read after the history, so this commit lands between that read and the removal.
        _history.OnGet = () =>
        {
            _history.OnGet = null;
            _history.Commit(Definition());
        };
    }

    Task Because() => Tick();

    [Fact] void should_never_remove_the_row() => _history.Store.DidNotReceive().Delete(Arg.Any<EventStoreSubscriptionId>());
    [Fact] async Task should_keep_the_registration() => (await _history.Store.Get(SubscriptionName)).ShouldNotBeNull();
    [Fact] void should_not_warn_about_the_subscription() => _logger.Warnings.Any(message => message.Contains($"'{SubscriptionName}'", StringComparison.Ordinal)).ShouldBeFalse();
}
