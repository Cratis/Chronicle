// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text;
using Cratis.Chronicle.Concepts.Events;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Json;
using Cratis.Chronicle.Schemas;
using Cratis.Chronicle.Storage.InMemory.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints.for_UniqueConstraintValidator.when_validating;

public class and_the_same_instant_was_claimed_with_another_offset : Specification
{
    static readonly EventSequenceNumber _originalClaim = 42L;
    readonly ExpandoObjectConverter _converter = new(new TypeFormats());
    readonly JsonSchema _schema = JsonSchema.FromJson("""{"type":"object","properties":{"moment":{"type":"string","format":"date-time"}}}""");
    UniqueConstraintValidator _validator;
    ConstraintValidationContext _context;
    ConstraintValidationResult _result;

    async Task Establish()
    {
        var definition = new UniqueConstraintDefinition("unique-moment", [new("recorded", ["moment"])]);
        var storage = new UniqueConstraintsStorage();
        var claim = new UniqueConstraintIndexUpdater(definition, WithMoment("2025-01-02T03:04:05Z"), storage);
        await claim.Update(_originalClaim);
        _validator = new(definition, storage);
        _context = WithMoment("2025-01-02T04:04:05+01:00");
    }

    async Task Because() => _result = await _validator.Validate(_context);

    [Fact] void should_refuse_the_duplicate_instant() => _result.IsValid.ShouldBeFalse();
    [Fact] void should_identify_the_original_claim() => _result.Violations.Single().SequenceNumber.ShouldEqual(_originalClaim);

    ConstraintValidationContext WithMoment(string value)
    {
        var content = _converter.ToExpandoObject(Encoding.UTF8.GetBytes($$"""{"moment":"{{value}}"}"""), _schema);
        return new([], EventSourceId.New(), "recorded", content);
    }
}
