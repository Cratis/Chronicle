// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.Server;

/// <summary>
/// Puts the exception handler middleware in front of the whole request pipeline, including the middleware that other
/// startup filters (such as Arc's) add, so <see cref="GlobalExceptionHandler"/> answers every escaping exception.
/// </summary>
/// <remarks>
/// It must be the first registered startup filter, since the first one wraps all the others. In the Development
/// environment ASP.NET Core adds its developer exception page inside the pipeline this filter wraps, so developers
/// still see exception details there; no other environment shows them.
/// </remarks>
internal sealed class ExceptionHandlerStartupFilter : IStartupFilter
{
    /// <inheritdoc/>
    public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
    {
        app.UseExceptionHandler();
        next(app);
    };
}
