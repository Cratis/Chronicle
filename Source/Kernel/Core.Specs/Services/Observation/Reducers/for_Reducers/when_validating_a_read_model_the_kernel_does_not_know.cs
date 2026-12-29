// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Observation.Reducers;

namespace Cratis.Chronicle.Services.Observation.Reducers.for_Reducers;

public class when_validating_a_read_model_the_kernel_does_not_know : Specification
{
    RegisterReducer _registration;
    Exception _exceptionForNull;
    Exception _exceptionForEmptyState;

    void Establish() => _registration = new()
    {
        EventStore = "store",
        Namespace = "ns",
        ConnectionId = "connection",
        Reducer = new() { ReducerId = "reducer", EventSequenceId = "log", ReadModel = "UnknownModel" }
    };

    void Because()
    {
        _exceptionForNull = Catch.Exception(() => Reducers.ValidateReadModelDefinition(_registration, null));
        _exceptionForEmptyState = Catch.Exception(() => Reducers.ValidateReadModelDefinition(_registration, default));
    }

    [Fact] void should_refuse_with_a_registration_failure() => _exceptionForNull.ShouldBeOfExactType<ReducerRegistrationFailed>();
    [Fact] void should_not_be_a_null_reference() => _exceptionForNull.GetBaseException().ShouldBeOfExactType<ReadModelNotRegisteredForReducer>();
    [Fact] void should_name_the_read_model() => _exceptionForNull.GetBaseException().Message.ShouldContain("UnknownModel");
    [Fact] void should_say_to_register_the_read_model_first() => _exceptionForNull.GetBaseException().Message.ShouldContain("Register the read model before");
    [Fact] void should_refuse_the_same_for_a_default_state() => _exceptionForEmptyState.GetBaseException().ShouldBeOfExactType<ReadModelNotRegisteredForReducer>();
}
