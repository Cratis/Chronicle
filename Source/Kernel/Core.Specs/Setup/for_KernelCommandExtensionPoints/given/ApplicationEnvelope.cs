// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc.Commands.ModelBound;

namespace Cratis.Chronicle.Setup.for_KernelCommandExtensionPoints.given;

/// <summary>
/// A generic application command, which can be closed over a kernel type.
/// </summary>
/// <typeparam name="T">The type of the content.</typeparam>
/// <param name="Content">The content.</param>
[Command]
public record ApplicationEnvelope<T>(T Content)
{
    public void Handle(ApplicationExtensionPointsRecorder recorder) => recorder.Handled = true;
}
