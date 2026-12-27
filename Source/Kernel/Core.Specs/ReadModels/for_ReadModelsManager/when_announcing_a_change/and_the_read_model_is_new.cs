// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_announcing_a_change;

public class and_the_read_model_is_new : for_ReadModelsManager.given.a_read_models_manager
{
    Task Because() => _manager.Register([DefinitionFor("orders", "Orders")]);

    [Fact] void should_not_announce_anything() => _announcer.ReceivedCalls().ShouldBeEmpty();
}
