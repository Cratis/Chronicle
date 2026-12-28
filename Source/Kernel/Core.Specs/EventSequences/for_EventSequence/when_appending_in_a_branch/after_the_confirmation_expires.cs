// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;

namespace Cratis.Chronicle.EventSequences.for_EventSequence.when_appending_in_a_branch;

public class after_the_confirmation_expires : given.an_event_sequence_in_a_branch
{
    readonly AdjustableClock _clock = new();
    Exception _error;
    long _writesAfterFirstAppend;

    protected override TimeProvider EventTimeProvider => _clock;

    async Task Establish()
    {
        await AppendAnEvent();
        _writesAfterFirstAppend = StateWrites;
        _clock.Now += TimeSpan.FromSeconds(2);
        _catalog.EnsureWritable(_scope).Returns<BranchDescriptor>(_ => throw new InvalidOperationException());
        _catalog.EnsureWritable(_scope, SequenceId).Returns<BranchDescriptor>(_ => throw new BranchIsMerging(_scope));
    }

    async Task Because() => _error = await Catch.Exception(() => AppendAnEvent());

    [Fact] void should_recheck_admission() => _error.ShouldBeOfExactType<BranchIsMerging>();
    [Fact] void should_not_save_the_registration_again() => StateWrites.ShouldEqual(_writesAfterFirstAppend);

    sealed class AdjustableClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = given.EventClock.Now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
