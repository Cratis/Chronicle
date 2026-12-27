// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks;

public class when_checking_time_of_day_text_support : given.named_sinks
{
    [Fact]
    async Task should_check_the_resolved_named_factory_without_creating_a_sink()
    {
        SinkName name = "reporting";
        var readModel = ReadModel(name) with { TimesOfDay = TimeOfDayFormat.Text };
        _namedFactory.EnsureCanKeepTimesOfDayAsText(string.Empty, string.Empty, readModel, name).Returns(Task.CompletedTask);

        await _sinks.EnsureCanKeepTimesOfDayAsText(readModel);

        await _namedFactory.Received(1).EnsureCanKeepTimesOfDayAsText(string.Empty, string.Empty, readModel, name);
        _namedFactory.DidNotReceive().CreateFor(Arg.Any<EventStoreName>(), Arg.Any<EventStoreNamespaceName>(), Arg.Any<ReadModelDefinition>(), Arg.Any<SinkName>());
    }

    [Fact]
    async Task should_refuse_for_factories_that_have_not_opted_in()
    {
        ISinkFactory factory = new ExistingFactory();
        var readModel = ReadModel(SinkName.Default) with { TimesOfDay = TimeOfDayFormat.Text };

        var error = await Catch.Exception(() => factory.EnsureCanKeepTimesOfDayAsText(string.Empty, string.Empty, readModel, SinkName.Default));

        error.ShouldBeOfExactType<SinkDoesNotSupportTimesOfDayAsText>();
        var refusal = (SinkDoesNotSupportTimesOfDayAsText)error!;
        refusal.ReadModel.ShouldEqual(readModel.Identifier);
        refusal.SinkType.ShouldEqual(factory.TypeId);
    }

    sealed class ExistingFactory : ISinkFactory
    {
        public SinkTypeId TypeId => WellKnownSinkTypes.SQL;

        public ISink CreateFor(EventStoreName eventStore, EventStoreNamespaceName @namespace, ReadModelDefinition readModel) => throw new InvalidOperationException("Capability checks must not create a sink.");
    }
}
