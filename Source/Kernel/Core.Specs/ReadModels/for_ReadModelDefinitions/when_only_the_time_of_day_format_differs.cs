// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.ReadModels;
using Cratis.Chronicle.ReadModels.for_ReadModelsManager.given;

namespace Cratis.Chronicle.ReadModels.for_ReadModelDefinitions;

public class when_only_the_time_of_day_format_differs : Specification
{
    readonly ReadModelDefinition _original = a_read_models_manager.DefinitionFor("model", "Model");
    bool _equal;

    void Because() => _equal = ReadModelDefinitions.AreEqual(_original, _original with { TimesOfDay = TimeOfDayFormat.Text });

    [Fact] void should_treat_the_definitions_as_different() => _equal.ShouldBeFalse();
}
