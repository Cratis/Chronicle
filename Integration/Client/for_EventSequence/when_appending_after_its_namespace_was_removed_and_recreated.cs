// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Events;
using Cratis.Chronicle.EventSequences;
using Cratis.Chronicle.Integration.for_EventSequence.when_appending;
using context = Cratis.Chronicle.Integration.for_EventSequence.when_appending_after_its_namespace_was_removed_and_recreated.context;

namespace Cratis.Chronicle.Integration.for_EventSequence;

[Collection(ChronicleCollection.Name)]
public class when_appending_after_its_namespace_was_removed_and_recreated(context context) : Given<context>(context)
{
    public class context(ChronicleFixture chronicleFixture) : Specification(chronicleFixture)
    {
        public static readonly EventStoreNamespaceName Namespace = "recreated-tenant";

        readonly string _storeName = $"recreate-{Guid.NewGuid():N}"[..25];

        public override IEnumerable<Type> EventTypes => [typeof(SomeEvent)];
        public IAppendResult? Result { get; private set; }
        public Exception? AppendException { get; private set; }
        public IEnumerable<EventStoreNamespaceName> Namespaces { get; private set; } = [];
        public IEnumerable<AppendedEvent> Events { get; private set; } = [];

        async Task Because()
        {
            var store = await ChronicleClient.GetEventStore(_storeName, Namespace);
            await store.DiscoverAll();
            await store.EventTypes.Register();

            (await store.EventLog.Append("source", new SomeEvent("first"))).IsSuccess.ShouldBeTrue();
            (await store.EventLog.Append("source", new SomeEvent("second"))).IsSuccess.ShouldBeTrue();
            await store.RemoveNamespace(Namespace);

            AppendException = await Catch.Exception(async () =>
            {
                Result = await store.EventLog.Append("source", new SomeEvent("after removal"));
            });
            if (Result is not { IsSuccess: true }) return;

            Namespaces = await store.GetNamespaces();
            Events = await store.EventLog.GetFromSequenceNumber(EventSequenceNumber.First);
        }
    }

    [Fact]
    void should_append_successfully()
    {
        if (Context.Result is not { IsSuccess: true })
        {
            throw AssertionFailures.Create($"Append errors: {string.Join(", ", Context.Result?.Errors.Select(error => error.Value) ?? [])}. Exception: {Context.AppendException}");
        }
    }
    [Fact] void should_list_the_namespace_again() => Context.Namespaces.ShouldContain(context.Namespace);
    [Fact] void should_start_the_sequence_again_at_the_first_sequence_number() =>
        Context.Events.Single().Context.SequenceNumber.ShouldEqual(EventSequenceNumber.First);
}
