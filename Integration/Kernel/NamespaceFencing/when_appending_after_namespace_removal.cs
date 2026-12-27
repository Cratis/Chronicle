// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using context = Cratis.Chronicle.Kernel.Integration.NamespaceFencing.when_appending_after_namespace_removal.context;

namespace Cratis.Chronicle.Kernel.Integration.NamespaceFencing;

[Collection(NamespaceFenceCollection.Name)]
public class when_appending_after_namespace_removal(context context) : Given<context>(context)
{
    [Fact]
    void should_append_successfully()
    {
        if (Context.Result is not { IsSuccess: true })
        {
            throw AssertionFailures.Create($"Append errors: {string.Join(", ", Context.Result?.Errors.Select(error => error.Value) ?? [])}. Exception: {Context.AppendException}");
        }
    }

    [Fact] void should_start_at_the_first_sequence_number() => Context.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
    [Fact] void should_read_the_appended_value() => Context.Events.Single().Content.ShouldEqual(new NamespaceFenceValue("after removal"));

    public class context(NamespaceFenceFixture fixture) : given.a_named_namespace(fixture)
    {
        IEventSequence _sequence = null!;

        protected override bool StartWithBoundWriter => false;

        public IAppendResult? Result { get; private set; }
        public EventSequenceNumber SequenceNumber { get; private set; } = EventSequenceNumber.Unavailable;
        public Exception? AppendException { get; private set; }
        public IEnumerable<AppendedEvent> Events { get; private set; } = [];

        async Task Establish()
        {
            _store = await ChronicleClient.GetEventStore(_storeName, Tenant);
            await _store.RegisterAll();
            _sequence = _store.EventLog;
            var first = await _sequence.Append("source", new NamespaceFenceValue("before removal"));
            if (!first.IsSuccess)
            {
                throw AssertionFailures.Create($"Initial append errors: {string.Join(", ", first.Errors.Select(error => error.Value))}");
            }
            await RemoveAndWait(Tenant);
        }

        async Task Because()
        {
            AppendException = await Catch.Exception(async () =>
            {
                var result = await _sequence.Append("source", new NamespaceFenceValue("after removal"));
                Result = result;
                SequenceNumber = result.SequenceNumber;
            });
            if (Result is { IsSuccess: true }) Events = await _sequence.GetFromSequenceNumber(EventSequenceNumber.First);
        }
    }
}
