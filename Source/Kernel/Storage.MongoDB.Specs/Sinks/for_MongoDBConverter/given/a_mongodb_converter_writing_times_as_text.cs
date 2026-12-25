// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.Concepts.Sinks;
using Cratis.Chronicle.Schemas;
using Microsoft.Extensions.Logging.Abstractions;

namespace Cratis.Chronicle.Storage.MongoDB.Sinks.for_MongoDBConverter.given;

public class a_mongodb_converter_writing_times_as_text : Specification
{
    protected const string Earlier = "08:30:00.1230001";
    protected const string Later = "08:30:00.1230002";
    protected static readonly TimeOnly _earlier = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230001));
    protected static readonly TimeOnly _later = new TimeOnly(8, 30).Add(TimeSpan.FromTicks(1230002));

    protected MongoDBConverter _converter;

    void Establish()
    {
        var typeFormats = new TypeFormats();
        var model = new ReadModelDefinition(
            typeof(ReadModelWithTimes).FullName,
            nameof(ReadModelWithTimes),
            nameof(ReadModelWithTimes),
            ReadModelOwner.Client,
            ReadModelSource.Code,
            ReadModelObserverType.Projection,
            ReadModelObserverIdentifier.Unspecified,
            SinkDefinition.None,
            new Dictionary<ReadModelGeneration, JsonSchema>
            {
                { ReadModelGeneration.First, JsonSchema.FromType<ReadModelWithTimes>() },
            },
            []);
        _converter = new(
            new ExpandoObjectConverter(typeFormats, TimeOfDayFormat.Text),
            typeFormats,
            model,
            NullLogger<MongoDBConverter>.Instance,
            TimeOfDayFormat.Text);
    }
}
