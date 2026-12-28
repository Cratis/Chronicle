// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;

namespace Cratis.Chronicle.ReadModels.for_ReadModelsCompliance.when_round_tripping;

public class and_formatted_values_are_protected : given.protected_formatted_values
{
    ExpandoObject _stored;
    IDictionary<string, object?> _released;

    async Task Establish() => _stored = await _compliance.Apply("store", "namespace", _schema, Subject, CreateInstance());

    async Task Because() => _released = await _compliance.Release("store", "namespace", _schema, _stored);

    [Fact] void should_keep_the_offset() => ((DateTimeOffset)_released["recordedAt"]!).Offset.ShouldEqual(TimeSpan.FromHours(5.5));

    [Theory]
    [InlineData("reference")]
    [InlineData("recordedAt")]
    [InlineData("bornOn")]
    [InlineData("wakesAt")]
    [InlineData("slept")]
    [InlineData("note")]
    void should_release_the_original_value(string property) => _released[property].ShouldEqual(_values[property]);
}
