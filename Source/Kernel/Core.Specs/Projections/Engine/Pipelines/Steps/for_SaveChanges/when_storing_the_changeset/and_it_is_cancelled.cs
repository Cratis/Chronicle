// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Projections.Engine.Pipelines.Steps.for_SaveChanges.when_storing_the_changeset;

public class and_it_is_cancelled : given.a_changeset_storage_that_fails
{
    Task Because() => SaveWhenStoringFailsWith(new OperationCanceledException());

    [Fact] void should_stop() => _error.ShouldBeOfExactType<OperationCanceledException>();
}
