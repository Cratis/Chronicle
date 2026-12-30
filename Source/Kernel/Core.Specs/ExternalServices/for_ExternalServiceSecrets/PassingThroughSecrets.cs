// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Makes a substitute <see cref="IExternalServiceSecrets"/> hand definitions back unchanged, for specs that are not about credentials.
/// </summary>
public static class PassingThroughSecrets
{
    /// <summary>
    /// Makes the substitute return what it is given.
    /// </summary>
    /// <param name="secrets">The substitute.</param>
    /// <returns>The same substitute.</returns>
    public static IExternalServiceSecrets PassingThrough(this IExternalServiceSecrets secrets)
    {
        secrets.Reveal(Arg.Any<Concepts.ExternalServices.ExternalServiceDefinition>()).Returns(_ => _.Arg<Concepts.ExternalServices.ExternalServiceDefinition>());
        secrets.RevealOperations(Arg.Any<Concepts.ExternalServices.ExternalServiceDefinition>()).Returns(_ => _.Arg<Concepts.ExternalServices.ExternalServiceDefinition>());
        secrets.Protect(Arg.Any<Concepts.ExternalServices.ExternalServiceDefinition>(), Arg.Any<Concepts.ExternalServices.ExternalServiceDefinition?>()).Returns(_ => _.ArgAt<Concepts.ExternalServices.ExternalServiceDefinition>(0));
        return secrets;
    }
}
