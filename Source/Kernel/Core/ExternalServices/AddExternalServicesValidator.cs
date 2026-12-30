// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Captures.Engine;
using Cratis.Chronicle.Helpers;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents the validator for <see cref="AddExternalServices"/>.
/// </summary>
internal class AddExternalServicesValidator : CommandValidator<AddExternalServices>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AddExternalServicesValidator"/> class without operator approvals, so managed identity is refused.
    /// </summary>
    public AddExternalServicesValidator()
        : this(null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AddExternalServicesValidator"/> class.
    /// </summary>
    /// <param name="targetPolicy">The operator approvals a managed identity is held to. Without it managed identity is refused.</param>
    public AddExternalServicesValidator(IExternalServiceTargetPolicy? targetPolicy)
        : this(targetPolicy, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AddExternalServicesValidator"/> class.
    /// </summary>
    /// <param name="targetPolicy">The operator approvals a managed identity is held to. Without it managed identity is refused.</param>
    /// <param name="secrets">The <see cref="ISecretResolver"/> that tells whether a secret an operation declares is stored. Without it that is not checked.</param>
    public AddExternalServicesValidator(IExternalServiceTargetPolicy? targetPolicy, ISecretResolver? secrets)
    {
        var managedIdentity = new ExternalServiceManagedIdentityRules(targetPolicy);

        RuleFor(_ => _.EventStore).NotEmpty().WithMessage("Event store name is required.");
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        RuleFor(_ => _.ExternalServices).NotEmpty().WithMessage("At least one external service is required.");
        RuleFor(_ => _).Custom((command, context) =>
        {
            foreach (var definition in command.ExternalServices.Where(_ => _.Endpoint?.Http?.ManagedIdentity is not null))
            {
                var identity = definition.Endpoint.Http!.ManagedIdentity!;
                foreach (var problem in managedIdentity.Problems(identity.ClientId, identity.Scope, definition.Endpoint.Http.Url, command.EventStore))
                {
                    context.AddFailure(problem);
                }
            }
        });
        if (secrets is not null)
        {
            RuleFor(_ => _).CustomAsync(async (command, context, _) =>
            {
                foreach (var definition in command.ExternalServices.Where(_ => _.Endpoint?.Writes is not null))
                {
                    foreach (var problem in await ExternalServiceSecretRules.Missing(secrets, command.EventStore, definition.Name, definition.Endpoint.Writes))
                    {
                        context.AddFailure(problem);
                    }
                }
            });
        }

        RuleForEach(_ => _.ExternalServices).ChildRules(service =>
        {
            service.RuleFor(_ => _.Name).NotEmpty().WithMessage("External service name is required.");
            service.RuleFor(_ => _.Endpoint.Http!.Headers).SetValidator(new CustomHttpHeadersValidator())
                .When(_ => _.Endpoint.Type is Contracts.ExternalServices.ExternalServiceEndpointType.Http or Contracts.ExternalServices.ExternalServiceEndpointType.Grpc && _.Endpoint.Http is not null);
            service.RuleFor(_ => _.Endpoint.Schema!)
                .Must(schema => Enum.IsDefined(schema.Source))
                .WithMessage("The gRPC schema source is not known.")
                .When(_ => _.Endpoint.Schema is not null);
            service.RuleFor(_ => _.Endpoint.Schema!)
                .Must((definition, schema) => definition.Endpoint.Type == Contracts.ExternalServices.ExternalServiceEndpointType.Grpc)
                .WithMessage("A descriptor schema is only for a gRPC external service.")
                .When(_ => _.Endpoint.Schema is { Source: Contracts.ExternalServices.GrpcSchemaSource.Descriptor });
            service.RuleFor(_ => _.Endpoint.Schema!)
                .Custom((schema, context) =>
                {
                    var problem = GrpcDescriptorSet.Problem(schema.FileDescriptorSet);
                    if (problem is not null)
                    {
                        context.AddFailure($"The gRPC descriptor set is not usable: {problem}");
                    }
                })
                .When(_ => _.Endpoint.Schema is { Source: Contracts.ExternalServices.GrpcSchemaSource.Descriptor });
            service.RuleFor(_ => _.Endpoint).Custom((endpoint, context) =>
            {
                foreach (var problem in ExternalServiceWritesRules.Problems(endpoint.Type, endpoint.Writes))
                {
                    context.AddFailure(problem);
                }
            });
        });
    }
}
