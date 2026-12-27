// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;

namespace Cratis.Chronicle.Storage.Sinks.for_Sinks.when_getting_for_known_type;

public class and_the_observer_type_changes : given.a_sink_factory
{
    ReadModelDefinition _changed;
    ISink _sinkForChanged;
    ISink _result;

    void Establish()
    {
        _changed = _model with { ObserverType = ReadModelObserverType.Reducer };
        _sinkForChanged = Substitute.For<ISink>();
        _factory.CreateFor(string.Empty, string.Empty, _changed).Returns(_sinkForChanged);
    }

    async Task Because()
    {
        await _sinks.GetFor(_model);
        _result = await _sinks.GetFor(_changed);
    }

    [Fact] void should_return_a_sink_for_the_new_observer_type() => _result.ShouldEqual(_sinkForChanged);
}
