// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Storage;
using Microsoft.Extensions.DependencyInjection;

namespace Cratis.Chronicle.Sequences.for_AppendOnce.when_validating;

public class with_various_idempotency_keys : Specification
{
    readonly CommandScenario<AppendOnce> _scenario = ChronicleCommandScenario.For<AppendOnce>();
    CommandResult _empty;
    CommandResult _whitespace;
    CommandResult _tooLong;
    CommandResult _longestAllowed;
    CommandResult _reserved;

    void Establish()
    {
        var storage = Substitute.For<IStorage>();
        storage.HasEventStore(Arg.Any<EventStoreName>()).Returns(true);
        _scenario.Services.AddSingleton(storage);
    }

    static AppendOnce With(string key) => new("some-event-store", "some-namespace", "event-log", "some-event-source", "Default", "All", "Default", new EventType("SomeEvent", 1, false), "{}", key);

    async Task Because()
    {
        _empty = await _scenario.Validate(With(string.Empty));
        _whitespace = await _scenario.Validate(With("   "));
        _tooLong = await _scenario.Validate(With(new string('k', 513)));
        _longestAllowed = await _scenario.Validate(With(new string('k', 512)));
        _reserved = await _scenario.Validate(With("event-store-subscription:abc"));
    }

    [Fact] void should_refuse_an_empty_key() => _empty.ShouldNotBeSuccessful();
    [Fact] void should_refuse_a_whitespace_only_key() => _whitespace.ShouldNotBeSuccessful();
    [Fact] void should_refuse_a_key_of_513_characters() => _tooLong.ShouldNotBeSuccessful();
    [Fact] void should_refuse_a_key_reserved_for_subscription_forwarding() => _reserved.ShouldNotBeSuccessful();
    [Fact] void should_accept_a_key_of_512_characters() => _longestAllowed.ShouldBeValid();
}
