// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.ReadModels;
using Cratis.Chronicle.ReadModels;
using ReadModelDefinition = Cratis.Chronicle.Concepts.ReadModels.ReadModelDefinition;

namespace Cratis.Chronicle.Services.ReadModels.for_ReadModels;

public class when_the_unchanged_check_fails : given.all_dependencies
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task should_register_the_definition(bool many)
    {
        var manager = Substitute.For<IReadModelsManager>();
        _grainFactory.GetGrain<IReadModelsManager>(Arg.Any<string>()).Returns(manager);
        manager.IsUnchanged(Arg.Any<IEnumerable<ReadModelDefinition>>()).Returns(Task.FromException<bool>(new NotSupportedException()));
        var definition = _readModelDefinition.ToContract();

        if (many)
        {
            await _service.RegisterMany(new RegisterManyRequest { EventStore = "application", ReadModels = [definition] });
            await manager.Received(1).Register(Arg.Is<IEnumerable<ReadModelDefinition>>(batch => batch.Single().Identifier == _readModelDefinition.Identifier));
        }
        else
        {
            await _service.RegisterSingle(new RegisterSingleRequest { EventStore = "application", ReadModel = definition });
            await manager.Received(1).RegisterSingle(Arg.Is<ReadModelDefinition>(model => model.Identifier == _readModelDefinition.Identifier));
        }
    }
}
