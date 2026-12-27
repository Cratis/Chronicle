// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels.for_ReadModelsManager.given;
using Cratis.Chronicle.Schemas;
using ProtoBuf;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModelDefinitionConverters;

public class when_round_tripping_the_time_of_day_format : Specification
{
    [Theory]
    [InlineData(TimeOfDayFormat.Date)]
    [InlineData(TimeOfDayFormat.Text)]
    void should_preserve_the_format_on_the_wire(TimeOfDayFormat format)
    {
        var definition = a_read_models_manager.DefinitionFor("model", "Model") with
        {
            Schemas = new Dictionary<ReadModelGeneration, JsonSchema> { [ReadModelGeneration.First] = new JsonSchema() },
            TimesOfDay = format
        };

        var contract = Serializer.DeepClone(definition.ToContract());

        contract.ToChronicle(contract.Owner, contract.Source).TimesOfDay.ShouldEqual(format);
    }
}
