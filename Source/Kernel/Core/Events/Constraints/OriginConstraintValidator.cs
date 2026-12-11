// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Events.Constraints;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents a validator that checks a constraint against the origin of a rehearsal or branch.
/// </summary>
/// <remarks>
/// Unique constraints hold across the whole path: a value claimed in the origin cannot be claimed again by another event
/// source in a rehearsal or branch. The origin is only read, never claimed in: the wrapped validator gets no batch
/// claims, so it neither reuses answers read from the rehearsal or branch nor records claims of its own, and this
/// validator offers no index update, so the origin's index is left as it is.
/// </remarks>
/// <param name="originValidator">The <see cref="IConstraintValidator"/> working on the origin's constraint storage.</param>
public class OriginConstraintValidator(IConstraintValidator originValidator) : IConstraintValidator
{
    /// <inheritdoc/>
    public IConstraintDefinition Definition => originValidator.Definition;

    /// <inheritdoc/>
    public bool CanValidate(ConstraintValidationContext context) => originValidator.CanValidate(context);

    /// <inheritdoc/>
    public Task<ConstraintValidationResult> Validate(ConstraintValidationContext context) =>
        originValidator.Validate(new(
            [originValidator],
            context.EventSourceId,
            context.EventTypeId,
            context.Content,
            context.EventSourceType,
            context.EventStreamType,
            context.EventStreamId));
}
