// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Configuration;
using Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_registering_a_read_model_again;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class and_the_resolved_sink_changed : given_named_sinks
{
    bool _unchanged;

    async Task Establish()
    {
        await _manager.Register([Orders()]);
        _options.Value = new ChronicleOptions { Sinks = new() { ReadModels = "reporting", Configurations = Sinks.Configurations } };
    }

    async Task Because() => _unchanged = await _manager.IsUnchanged([Orders()]);

    [Fact] void should_require_registration() => _unchanged.ShouldBeFalse();
}
