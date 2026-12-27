// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;
using Cratis.Chronicle.Identities;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.given;

/// <summary>
/// An application command deriving from a kernel command, whose handler it inherits.
/// </summary>
[Command]
#pragma warning disable ARC0004 // The inherited handler is what this covers; Arc finds it at runtime.
public record ApplicationRenameIdentity() : RenameIdentity("shop", "Default", "identity-subject", "Renamed");
#pragma warning restore ARC0004
