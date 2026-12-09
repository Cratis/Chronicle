// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Contracts.Projections;
using Cratis.Chronicle.Events;
using Cratis.Chronicle.Keys;
using Cratis.Serialization;

namespace Cratis.Chronicle.Projections.ModelBound.for_ModelBoundProjectionBuilder.when_building_model;

public class with_a_template_mapping : Specification
{
    ProjectionDefinition _result;

    void Because() => _result = new ModelBoundProjectionBuilder(new CamelCaseNamingPolicy(), new EventTypesForSpecifications([typeof(PersonRegistered)]))
        .Build(typeof(Person));

    [Fact] void should_render_the_template_using_the_event_naming_policy() => _result.From.Single().Value.Properties["fullName"].ShouldEqual("`${firstName} ${lastName}`");

    [Fact] void should_keep_the_set_once_operation() => _result.From.Single().Value.Properties["originalName"].ShouldEqual("$setOnce(`${firstName} ${lastName}`)");

    [EventType]
    record PersonRegistered(string FirstName, string LastName);

    record Person(
        [Key] Guid Id,
        [SetFromTemplate<PersonRegistered>("${FirstName} ${LastName}")] string FullName,
        [property: SetFromTemplate<PersonRegistered>("${FirstName} ${LastName}", SetOnce = true)] string OriginalName);
}
