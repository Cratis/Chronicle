// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Dynamic;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Storage.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_OriginConstraintValidator.when_validating;

public class and_the_origin_holds_the_value_for_another_event_source : Specification
{
    static readonly EventType _eventType = new("name-claimed", 1);
    IUniqueConstraintsStorage _origin;
    OriginConstraintValidator _validator;
    ConstraintValidationContext _context;
    ConstraintValidationResult _result;

    void Establish()
    {
        _origin = Substitute.For<IUniqueConstraintsStorage>();
        _origin.IsAllowed(Arg.Any<EventSourceId>(), Arg.Any<UniqueConstraintDefinition>(), Arg.Any<UniqueConstraintValue>()).Returns((false, 7U));
        _validator = new(new UniqueConstraintValidator(new("unique-name", [new(_eventType.Id, ["Name"])]), _origin));

        var content = new ExpandoObject();
        ((IDictionary<string, object?>)content)["Name"] = "Ada";
        _context = new([_validator], "user-2", _eventType.Id, content);
    }

    async Task Because() => _result = await _validator.Validate(_context);

    [Fact] void should_refuse_the_value() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_point_at_the_origin_event_holding_it() => _result.Violations[0].SequenceNumber.ShouldEqual(7U);
    [Fact] void should_offer_no_index_update_for_the_origin() => (_validator is IHaveUpdateConstraintIndex).ShouldBeFalse();
}
