// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Branches;
using Cratis.Chronicle.Concepts.Events.Constraints;
using Cratis.Chronicle.Concepts.EventSequences;
using Cratis.Chronicle.Storage;
using Cratis.DependencyInjection;

namespace Cratis.Chronicle.Events.Constraints;

/// <summary>
/// Represents an implementation of <see cref="IConstraintValidationFactory"/>.
/// </summary>
/// <param name="storage">The <see cref="IStorage"/> to use.</param>
[Singleton]
public class ConstraintValidationFactory(IStorage storage) : IConstraintValidationFactory
{
    /// <inheritdoc/>
    public async Task<IConstraintValidation> Create(EventSequenceKey eventSequenceKey)
    {
        var eventStore = storage.GetEventStore(eventSequenceKey.EventStore);
        var namespaceStorage = eventStore.GetNamespace(eventSequenceKey.Namespace);
        var uniqueConstraintsStorage = namespaceStorage.GetUniqueConstraintsStorage(eventSequenceKey.EventSequenceId);
        var uniqueEventTypeConstraintsStorage = namespaceStorage.GetUniqueEventTypesConstraints(eventSequenceKey.EventSequenceId);
        var closedStreamsStorage = namespaceStorage.GetClosedStreamsConstraints(eventSequenceKey.EventSequenceId);
        var definitions = (await eventStore.Constraints.GetDefinitions()).Where(definition => definition.AppliesTo(eventSequenceKey.EventSequenceId)).ToArray();
        var closingDefinitions = definitions.OfType<ClosesStreamConstraintDefinition>().ToArray();
        var closedStreamDimensions = (await closedStreamsStorage.GetDimensionsInUse()).Concat(closingDefinitions.Select(definition => definition.Dimensions)).Distinct().ToArray();

        // A constraint that does not apply to this event sequence gets no validator at all, which skips both its
        // validation and the index update that follows a successful append - so the sequence never claims a value
        // it could only release through removal events appended to that same sequence.
        var validators = definitions
            .Where(_ => _.AppliesTo(eventSequenceKey.EventSequenceId))
            .Select<IConstraintDefinition, IConstraintValidator>(_ => _ switch
            {
                UniqueConstraintDefinition unique => new UniqueConstraintValidator(unique, uniqueConstraintsStorage),
                UniqueEventTypeConstraintDefinition uniqueEventType => new UniqueEventTypeConstraintValidator(uniqueEventType, uniqueEventTypeConstraintsStorage),
                ClosesStreamConstraintDefinition closing => new ClosesStreamConstraintValidator(closing, closedStreamsStorage),
                _ => throw new UnknownConstraintType(_.GetType())
            })
            .Append(new ClosedStreamConstraintValidator(closedStreamsStorage, closedStreamDimensions, closingDefinitions))
            .Concat(OriginValidatorsFor(eventStore, eventSequenceKey, definitions))
            .ToArray();

        return new ConstraintValidation(validators);
    }

    /// <summary>
    /// Create the validators checking unique constraints against the origin of a rehearsal or branch, so uniqueness holds
    /// across the whole path. Main and event sequences that stay on main get none.
    /// </summary>
    /// <param name="eventStore">The <see cref="IEventStoreStorage"/> of the event store.</param>
    /// <param name="eventSequenceKey">The <see cref="EventSequenceKey"/> validated for.</param>
    /// <param name="definitions">The constraint definitions that apply to the event sequence.</param>
    /// <returns>The validators working on the origins.</returns>
    static IConstraintValidator[] OriginValidatorsFor(IEventStoreStorage eventStore, EventSequenceKey eventSequenceKey, IConstraintDefinition[] definitions)
    {
        if (!BranchScope.TryParse(eventSequenceKey.Namespace, out var scope) || !BranchRules.IsBranched(eventSequenceKey.EventSequenceId))
        {
            return [];
        }

        return scope.Path.SelectMany(originNamespace =>
        {
            var origin = eventStore.GetNamespace(originNamespace);
            var uniqueConstraints = origin.GetUniqueConstraintsStorage(eventSequenceKey.EventSequenceId);
            var uniqueEventTypes = origin.GetUniqueEventTypesConstraints(eventSequenceKey.EventSequenceId);
            return definitions
                .Select<IConstraintDefinition, IConstraintValidator?>(definition => definition switch
                {
                    UniqueConstraintDefinition unique => new OriginConstraintValidator(new UniqueConstraintValidator(unique, uniqueConstraints)),
                    UniqueEventTypeConstraintDefinition uniqueEventType => new OriginConstraintValidator(new UniqueEventTypeConstraintValidator(uniqueEventType, uniqueEventTypes)),
                    _ => null
                })
                .OfType<IConstraintValidator>();
        }).ToArray();
    }
}
