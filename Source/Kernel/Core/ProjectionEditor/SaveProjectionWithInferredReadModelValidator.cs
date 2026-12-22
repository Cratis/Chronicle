// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.ReadModels;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.ProjectionEditor;

/// <summary>
/// Represents a validator for <see cref="SaveProjectionWithInferredReadModel"/>.
/// </summary>
internal class SaveProjectionWithInferredReadModelValidator : CommandValidator<SaveProjectionWithInferredReadModel>
{
    readonly IGrainFactory _grainFactory;

    /// <summary>
    /// Initializes a new instance of the <see cref="SaveProjectionWithInferredReadModelValidator"/> class.
    /// </summary>
    /// <param name="grainFactory"><see cref="IGrainFactory"/> for checking existing read model definitions.</param>
    public SaveProjectionWithInferredReadModelValidator(IGrainFactory grainFactory)
    {
        _grainFactory = grainFactory;

        RuleFor(_ => _.EventStore).NotSystemEventStore();

        RuleFor(_ => _.ReadModelDisplayName)
            .NotEmpty()
            .WithMessage("Read model name is required.");

        RuleFor(_ => _)
            .MustAsync(NotHaveExistingReadModel)
            .WithMessage("A read model with this name already exists.");
    }

    async Task<bool> NotHaveExistingReadModel(SaveProjectionWithInferredReadModel command, CancellationToken cancellationToken)
    {
        // The command is already authorized, so read definitions directly from its store.
        var definitions = await _grainFactory.GetReadModelsManager(command.EventStore).GetDefinitions();
        var identifier = command.ToIdentifier();
        return !definitions.Any(definition => definition.Identifier.Value == identifier);
    }
}
