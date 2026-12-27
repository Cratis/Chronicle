// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Arc;

namespace Cratis.Chronicle.Server.for_KernelHostComposition.given;

/// <summary>
/// The Kernel's authenticated host with <see cref="ArcOptions.RequireAuthenticationByDefault"/> turned on.
/// </summary>
public class an_authenticated_kernel_pipeline_requiring_authentication_by_default : an_authenticated_kernel_pipeline
{
    protected ArcOptions _arc;

    protected override void ConfigureArc(ArcOptions options)
    {
        base.ConfigureArc(options);
        options.RequireAuthenticationByDefault = true;
        _arc = options;
    }
}
