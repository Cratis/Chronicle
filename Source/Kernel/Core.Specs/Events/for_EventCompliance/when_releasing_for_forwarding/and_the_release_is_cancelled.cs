// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events;

namespace Cratis.Chronicle.Events.for_EventCompliance.when_releasing_for_forwarding;

public class and_the_release_is_cancelled : Specification
{
    const string Subject = "private-subject";
    const string ProtectedValue = "private-value";
    CancellationTokenSource _cancellation;
    OperationCanceledException _cancelled;
    Exception _error;

    void Establish()
    {
        _cancellation = new CancellationTokenSource();
        _cancellation.Cancel();
        _cancelled = new OperationCanceledException(Subject, new InvalidOperationException(ProtectedValue), _cancellation.Token);
    }

    async Task Because() => _error = await Catch.Exception(() => EventCompliance.ReleaseForForwarding(() => Task.FromException<AppendedEvent[]>(_cancelled)));

    void Destroy() => _cancellation.Dispose();

    [Fact] void should_still_be_a_cancellation() => _error.ShouldBeOfExactType<OperationCanceledException>();
    [Fact] void should_keep_the_cancellation_token() => ((OperationCanceledException)_error).CancellationToken.ShouldEqual(_cancellation.Token);
    [Fact] void should_not_carry_the_subject_or_protected_value() => new[] { Subject, ProtectedValue }.Any(_error.Message.Contains).ShouldBeFalse();
    [Fact] void should_not_keep_the_causes() => _error.InnerException.ShouldBeNull();
}
