// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;

namespace Cratis.Chronicle.Imports.for_Import.given;

/// <summary>
/// Gives a grain constructed by a spec a runtime, so that what it asks of its activation can be observed.
/// </summary>
public static class ActivationRuntime
{
    public static IGrainRuntime For(Grain grain)
    {
        var runtime = Substitute.For<IGrainRuntime>();
        typeof(Grain)
            .GetFields(BindingFlags.NonPublic | BindingFlags.Instance)
            .Single(_ => _.FieldType == typeof(IGrainRuntime))
            .SetValue(grain, runtime);
        return runtime;
    }
}
