// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;

namespace Cratis.Chronicle.XUnit.Integration.for_ChronicleOrleansInProcessWebApplicationFactory.given;

/// <summary>
/// An application command that declares no authorization, so only the authentication default protects it.
/// </summary>
[Command]
public record UndeclaredApplicationCommand
{
    public void Handle(UndeclaredApplicationCommandRuns runs) => runs.Count++;
}
