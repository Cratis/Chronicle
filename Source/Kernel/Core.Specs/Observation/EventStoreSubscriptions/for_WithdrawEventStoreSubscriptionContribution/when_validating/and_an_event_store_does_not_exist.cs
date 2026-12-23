// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Observation.EventStoreSubscriptions.for_WithdrawEventStoreSubscriptionContribution.when_validating;

public class and_an_event_store_does_not_exist : Specification
{
    readonly CommandScenario<WithdrawEventStoreSubscriptionContribution> _missingSource = ChronicleCommandScenario.For<WithdrawEventStoreSubscriptionContribution>();
    readonly CommandScenario<WithdrawEventStoreSubscriptionContribution> _missingTarget = ChronicleCommandScenario.For<WithdrawEventStoreSubscriptionContribution>();
    CommandResult _missingSourceResult;
    CommandResult _missingTargetResult;

    void Establish()
    {
        _missingSource.Services.AddSingleton(StorageWithOnly("target"));
        _missingTarget.Services.AddSingleton(StorageWithOnly("source"));
    }

    async Task Because()
    {
        _missingSourceResult = await _missingSource.Validate(Command());
        _missingTargetResult = await _missingTarget.Validate(Command());
    }

    [Fact] void should_accept_a_source_that_does_not_exist_yet() => _missingSourceResult.ShouldBeSuccessful();
    [Fact] void should_refuse_a_missing_target() => _missingTargetResult.ShouldHaveValidationErrors();

    static WithdrawEventStoreSubscriptionContribution Command() => new("source", "target", "subscription", "source-owner");

    static IStorage StorageWithOnly(string existing)
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(call => call.Arg<EventStoreName>().Value == existing);
        return storage;
    }
}
