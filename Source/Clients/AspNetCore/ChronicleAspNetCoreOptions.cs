// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.ComponentModel.DataAnnotations;
using Cratis.Chronicle.AspNetCore.Auditing;
using Cratis.Chronicle.AspNetCore.Namespaces;

namespace Microsoft.AspNetCore.Builder;

/// <summary>
/// Represents the ASP.NET Core–specific settings for connecting to Chronicle.
/// </summary>
/// <remarks>
/// Extends <see cref="Cratis.Chronicle.ChronicleClientOptions"/> with settings that are specific to
/// ASP.NET Core hosting, such as HTTP header–based namespace resolution. For non-web hosts (worker
/// services, console apps), use <see cref="Cratis.Chronicle.ChronicleClientOptions"/> directly via the
/// <c language="csharp">IHostApplicationBuilder.AddCratisChronicle</c> extension in the DotNET client package.
/// </remarks>
public class ChronicleAspNetCoreOptions : Cratis.Chronicle.ChronicleClientOptions
{
    /// <summary>
    /// Initializes a new instance of the <see cref="ChronicleAspNetCoreOptions"/> class.
    /// </summary>
    public ChronicleAspNetCoreOptions()
    {
        EventStoreNamespaceResolverType = typeof(HttpHeaderEventStoreNamespaceResolver);
    }

    /// <summary>
    /// Gets or sets a value indicating whether startup filters install Chronicle's unit of work and causation middleware.
    /// Defaults to <see langword="true"/>. Set to <see langword="false"/> to place them explicitly with
    /// <see cref="ChronicleClientWebApplicationBuilderExtensions.UseCratisChronicle(IApplicationBuilder)"/> after authentication and authorization.
    /// </summary>
    public bool UseAutomaticMiddleware { get; set; } = true;

    /// <summary>
    /// Gets or sets which HTTP request details the causation middleware records.
    /// Defaults to <see cref="Cratis.Chronicle.AspNetCore.Auditing.CausationRequestDetails.All"/>.
    /// </summary>
    /// <remarks>
    /// Use <see cref="Cratis.Chronicle.AspNetCore.Auditing.CausationRequestDetails.RouteTemplateOnly"/> when URLs can carry personal data. The route template
    /// is only known when the middleware runs after routing, which requires <see cref="UseAutomaticMiddleware"/> to be
    /// <see langword="false"/>; with automatic placement only the method is recorded.
    /// </remarks>
    public CausationRequestDetails CausationRequestDetails { get; set; } = CausationRequestDetails.All;

    /// <summary>
    /// Gets or sets the name of the HTTP header to use for resolving the namespace.
    /// </summary>
    [Required]
    public string NamespaceHttpHeader { get; set; } = "x-cratis-tenant-id";

    /// <summary>
    /// Gets the settings for the request unit of work.
    /// </summary>
    public ChronicleUnitOfWorkOptions UnitOfWork { get; } = new();
}
