// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Auditing;
using Cratis.Collections;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Microsoft.Extensions.Primitives;

namespace Cratis.Chronicle.AspNetCore.Auditing;

/// <summary>
/// Represents a middleware for adding causation from ASP.NET requests.
/// </summary>
/// <remarks>
/// Initializes a new instance of the <see cref="CausationMiddleware"/> class.
/// </remarks>
/// <param name="causationManager">The <see cref="ICausationManager"/> to use.</param>
/// <param name="next">The next middleware.</param>
public class CausationMiddleware(ICausationManager causationManager, RequestDelegate next)
{
    /// <summary>
    /// The causation property for the actual request path.
    /// </summary>
    public const string CausationRouteProperty = "route";

    /// <summary>
    /// The causation property for the matched route template.
    /// </summary>
    public const string CausationRouteTemplateProperty = "routeTemplate";

    /// <summary>
    /// The causation property for the method.
    /// </summary>
    public const string CausationMethodProperty = "method";

    /// <summary>
    /// The causation property for the host.
    /// </summary>
    public const string CausationHostProperty = "host";

    /// <summary>
    /// The causation property for the protocol.
    /// </summary>
    public const string CausationProtocolProperty = "protocol";

    /// <summary>
    /// The causation property for the scheme.
    /// </summary>
    public const string CausationSchemeProperty = "scheme";

    /// <summary>
    /// The causation property for the query.
    /// </summary>
    public const string CausationQueryProperty = "query";

    /// <summary>
    /// The causation property for the HTTP Origin header value.
    /// </summary>
    public const string CausationOriginProperty = "origin";

    /// <summary>
    /// The causation property for the HTTP Referer value.
    /// </summary>
    public const string CausationRefererProperty = "referer";

    /// <summary>
    /// The causation property prefix for route values.
    /// </summary>
    public const string CausationRouteValuePrefix = "route-value";

    /// <summary>
    /// The causation type for ASP.NET requests.
    /// </summary>
    public static readonly CausationType CausationType = new("ASP.NET Request");

    readonly CausationRequestDetails _requestDetails;

    /// <summary>
    /// Initializes a new instance of the <see cref="CausationMiddleware"/> class with the configured request details.
    /// </summary>
    /// <param name="causationManager">The <see cref="ICausationManager"/> to use.</param>
    /// <param name="next">The next middleware.</param>
    /// <param name="options">The <see cref="ChronicleAspNetCoreOptions"/> deciding which request details to record.</param>
    [ActivatorUtilitiesConstructor]
    public CausationMiddleware(ICausationManager causationManager, RequestDelegate next, IOptions<ChronicleAspNetCoreOptions> options)
        : this(causationManager, next)
    {
        _requestDetails = options.Value.CausationRequestDetails;
    }

    /// <summary>
    /// Invoke the middleware.
    /// </summary>
    /// <param name="context">The <see cref="HttpContext"/>. </param>
    /// <returns>Awaitable task.</returns>
    public async Task InvokeAsync(HttpContext context)
    {
        if (!context.Request.Path.StartsWithSegments("/.cratis"))
        {
            // Anything but All, including undefined values, records the reduced set.
            var properties = _requestDetails == CausationRequestDetails.All
                ? GetAllDetails(context)
                : GetRouteTemplateDetails(context);

            causationManager.Add(CausationType, properties);
        }

        await next(context);
    }

    static Dictionary<string, string> GetAllDetails(HttpContext context)
    {
        var properties = new Dictionary<string, string>
            {
                { CausationRouteProperty, context.Request.Path },
                { CausationMethodProperty, context.Request.Method },
                { CausationHostProperty, context.Request.Host.Value ?? string.Empty },
                { CausationProtocolProperty, context.Request.Protocol },
                { CausationSchemeProperty, context.Request.Scheme },
                { CausationQueryProperty, context.Request.QueryString.ToString() },
            };

        AddRouteTemplate(context, properties);

        if (context.Request.Headers.Origin != StringValues.Empty)
        {
            properties[CausationOriginProperty] = context.Request.Headers.Origin.ToString();
        }

        if (context.Request.Headers.Origin != StringValues.Empty)
        {
            properties[CausationRefererProperty] = context.Request.Headers.Referer.ToString();
        }

        context.Request.RouteValues.ForEach(_ => properties.Add($"{CausationRouteValuePrefix}:{_.Key}", _.Value?.ToString() ?? string.Empty));
        return properties;
    }

    static Dictionary<string, string> GetRouteTemplateDetails(HttpContext context)
    {
        var properties = new Dictionary<string, string> { { CausationMethodProperty, context.Request.Method } };
        AddRouteTemplate(context, properties);
        return properties;
    }

    static void AddRouteTemplate(HttpContext context, Dictionary<string, string> properties)
    {
        if (context.GetEndpoint() is RouteEndpoint { RoutePattern.RawText: { Length: > 0 } template })
        {
            properties[CausationRouteTemplateProperty] = template;
        }
    }
}
