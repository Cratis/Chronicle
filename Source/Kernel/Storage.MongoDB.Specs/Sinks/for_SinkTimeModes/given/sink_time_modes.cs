// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Storage.MongoDB.Generations.Fencing;
using Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkCollections.given;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_SinkTimeModes.given;

public class sink_time_modes : sink_collections_over_a_substituted_database
{
    internal SinkTimeModes _modes;

    void Establish() => _modes = new(ModeFor(TimeOfDayFormat.Date), () => ModeFor(TimeOfDayFormat.Text), _collections);

    static SinkTimeMode ModeFor(TimeOfDayFormat format)
    {
        var converter = Substitute.For<IMongoDBConverter>();
        converter.TimeOfDayFormat.Returns(format);
        return new(converter, Substitute.For<IExpandoObjectConverter>(), Substitute.For<IChangesetConverter>(), Substitute.For<ISinkWrites>());
    }
}
