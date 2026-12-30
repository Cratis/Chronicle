// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands;
using Cratis.Chronicle.Contracts.ExternalServices;
using Cratis.Chronicle.Contracts.Security;
using Cratis.Chronicle.Helpers;
using Cratis.Chronicle.Secrets;
using Cratis.Chronicle.Sequences;
using FluentValidation;

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Represents the validator for <see cref="AddExternalService"/>.
/// </summary>
/// <remarks>
/// The command carries the fields of every endpoint and authorization kind at once, and which of them the
/// service actually stores is decided by <see cref="AddExternalService.EndpointType"/> and
/// <see cref="AddExternalService.AuthorizationType"/> - so each field is required only for the kind that
/// consumes it. Requiring them unconditionally would reject a perfectly valid HTTP service for leaving the
/// database fields blank. <see cref="AddExternalService.Id"/> is deliberately not required: the handler
/// falls back to the name when it is empty.
/// </remarks>
internal class AddExternalServiceValidator : CommandValidator<AddExternalService>
{
    /// <summary>
    /// Initializes a new instance of the <see cref="AddExternalServiceValidator"/> class without operator approvals, so managed identity is refused.
    /// </summary>
    public AddExternalServiceValidator()
        : this(null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AddExternalServiceValidator"/> class.
    /// </summary>
    /// <param name="targetPolicy">The operator approvals a managed identity is held to. Without it managed identity is refused.</param>
    public AddExternalServiceValidator(IExternalServiceTargetPolicy? targetPolicy)
        : this(targetPolicy, null)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="AddExternalServiceValidator"/> class.
    /// </summary>
    /// <param name="targetPolicy">The operator approvals a managed identity is held to. Without it managed identity is refused.</param>
    /// <param name="secrets">The <see cref="ISecretResolver"/> that tells whether a secret an operation declares is stored. Without it that is not checked.</param>
    public AddExternalServiceValidator(IExternalServiceTargetPolicy? targetPolicy, ISecretResolver? secrets)
    {
        var managedIdentity = new ExternalServiceManagedIdentityRules(targetPolicy);

        RuleFor(_ => _.EventStore).NotEmpty().WithMessage("Event store name is required.");
        RuleFor(_ => _.EventStore).NotSystemEventStore();
        RuleFor(_ => _.Name).NotEmpty().WithMessage("External service name is required.");

        When(_ => _.EndpointType is ExternalServiceEndpointType.Http or ExternalServiceEndpointType.Grpc, () =>
        {
            RuleFor(_ => _.Url).NotEmpty().WithMessage("Url is required for an HTTP or gRPC endpoint.");
            RuleFor(_ => _.Headers).SetValidator(new CustomHttpHeadersValidator());
        });

        When(_ => _.EndpointType is ExternalServiceEndpointType.MsSql or ExternalServiceEndpointType.PostgreSql, () =>
        {
            RuleFor(_ => _.Host).NotEmpty().WithMessage("Host is required for a database endpoint.");
            RuleFor(_ => _.Database).NotEmpty().WithMessage("Database is required for a database endpoint.");
        });

        RuleFor(_ => _.Writes).Custom((writes, context) =>
        {
            foreach (var problem in ExternalServiceWritesRules.Problems(context.InstanceToValidate.EndpointType, writes))
            {
                context.AddFailure(problem);
            }
        });

        if (secrets is not null)
        {
            RuleFor(_ => _).CustomAsync(async (command, context, _) =>
            {
                foreach (var problem in await ExternalServiceSecretRules.Missing(secrets, command.EventStore, command.Name, command.Writes))
                {
                    context.AddFailure(problem);
                }
            });
        }

        When(_ => _.AuthorizationType == AuthorizationType.Basic, () =>
        {
            RuleFor(_ => _.BasicUsername).NotEmpty().WithMessage("Username is required when using basic authorization.");
            RuleFor(_ => _.BasicPassword).NotEmpty().WithMessage("Password is required when using basic authorization.");
        });

        When(_ => _.AuthorizationType == AuthorizationType.Bearer, () =>
            RuleFor(_ => _.BearerToken).NotEmpty().WithMessage("Token is required when using bearer authorization."));

        When(_ => _.AuthorizationType == AuthorizationType.OAuth, () =>
        {
            RuleFor(_ => _.OAuthAuthority).NotEmpty().WithMessage("OAuth Authority is required when using OAuth authorization.");
            RuleFor(_ => _.OAuthClientId).NotEmpty().WithMessage("OAuth Client ID is required when using OAuth authorization.");
            RuleFor(_ => _.OAuthClientSecret).NotEmpty().WithMessage("OAuth Client Secret is required when using OAuth authorization.");
        });

        When(_ => _.AuthorizationType == AuthorizationType.ManagedIdentity, () =>
            RuleFor(_ => _).Custom((command, context) =>
            {
                foreach (var problem in managedIdentity.Problems(command.ManagedIdentityClientId, command.ManagedIdentityScope, command.Url, command.EventStore))
                {
                    context.AddFailure(problem);
                }
            }));
    }
}
