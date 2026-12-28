// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.AspNetCore.Auditing;

/// <summary>
/// Represents which HTTP request details <see cref="CausationMiddleware"/> records as causation.
/// </summary>
public enum CausationRequestDetails
{
    /// <summary>
    /// Records every request detail, including the path, query string and route values.
    /// </summary>
    All = 0,

    /// <summary>
    /// Records only the method and the route template. Without a matched route template, only the method is recorded.
    /// </summary>
    RouteTemplateOnly = 1
}
