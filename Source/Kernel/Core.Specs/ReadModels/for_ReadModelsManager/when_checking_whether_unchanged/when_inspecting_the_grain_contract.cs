// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Orleans.Concurrency;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsManager.when_checking_whether_unchanged;

public class when_inspecting_the_grain_contract : Specification
{
    bool _alwaysInterleaves;

    void Because() => _alwaysInterleaves = Attribute.IsDefined(
        typeof(IReadModelsManager).GetMethod(nameof(IReadModelsManager.IsUnchanged))!, typeof(AlwaysInterleaveAttribute));

    [Fact] void should_not_queue_behind_registration() => _alwaysInterleaves.ShouldBeTrue();
}
