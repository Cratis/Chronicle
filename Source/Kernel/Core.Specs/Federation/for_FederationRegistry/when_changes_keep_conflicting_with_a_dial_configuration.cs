// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;

namespace Cratis.Chronicle.Federation.for_FederationRegistry;

public class when_changes_keep_conflicting_with_a_dial_configuration : given.a_federation_registry
{
    int _conflicts;
    Exception? _failure;

    async Task Because()
    {
        _beforeDialAppend = () =>
        {
            if (++_conflicts <= 4)
            {
                Seed(FederationDial.BindingId, new FederationDialConfigured($"customer-{_conflicts}", "Default", "hosted", false, []));
            }

            return Task.CompletedTask;
        };
        _failure = await Catch.Exception(() => _registry.ConfigureDial(new FederationDialOptions { Enabled = true, EventStore = "customer" }, false));
    }

    [Fact] void should_fail_visibly_without_appending_after_three_conflicts() =>
        (_failure is FederationEventAppendFailed, _conflicts, _appended.Count).ShouldEqual((true, 3, 0));
}
