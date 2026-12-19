// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Testing.Commands;
using Cratis.Chronicle.Concepts;

namespace Cratis.Chronicle.EventTypes.for_RerunEventTypeGenerationBackfill;

public class when_the_namespace_does_not_exist : given.a_rerun_command
{
    void Establish() => _eventStore.Namespaces.IsListed(Arg.Any<EventStoreNamespaceName>()).Returns(false);

    async Task Because() => _result = await _scenario.Validate(new("store", "missing", _typeId));

    [Fact] void should_have_validation_errors() => _result.ShouldHaveValidationErrors();
}
