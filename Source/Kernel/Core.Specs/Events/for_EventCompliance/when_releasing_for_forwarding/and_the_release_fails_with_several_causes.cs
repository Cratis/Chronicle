// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Storage.Compliance;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_forwarding;

public class and_the_release_fails_with_several_causes : Specification
{
    const string FirstSecret = "private-subject";
    const string SecondSecret = "private-value";
    AggregateException _failure;
    Exception _error;

    void Establish() => _failure = new AggregateException(
        new MissingEncryptionKey(FirstSecret),
        new FormatException(SecondSecret));

    async Task Because() => _error = await Catch.Exception(() => EventCompliance.ReleaseForForwarding(() => Task.FromException<AppendedEvent[]>(_failure)));

    [Fact] void should_name_the_first_cause_type() => _error.Message.ShouldContain(nameof(MissingEncryptionKey));
    [Fact] void should_name_the_second_cause_type() => _error.Message.ShouldContain(nameof(FormatException));
    [Fact] void should_not_carry_any_cause_message() => new[] { FirstSecret, SecondSecret }.Any(_error.Message.Contains).ShouldBeFalse();
    [Fact] void should_not_keep_the_causes() => _error.InnerException.ShouldBeNull();
}
