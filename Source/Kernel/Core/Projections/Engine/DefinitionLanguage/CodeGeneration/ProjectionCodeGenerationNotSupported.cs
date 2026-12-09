// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using Cratis.Chronicle.Concepts.Projections;

namespace Cratis.Chronicle.Projections.Engine.DeclarationLanguage.CodeGeneration;

/// <summary>
/// The exception that is thrown when code is asked for in a language and style its client has no API for.
/// </summary>
public class ProjectionCodeGenerationNotSupported : Exception
{
    /// <summary>
    /// Initializes the failure for an unsupported projection API.
    /// </summary>
    /// <param name="language">The requested language.</param>
    /// <param name="style">The requested style.</param>
    public ProjectionCodeGenerationNotSupported(ProjectionCodeLanguage language, ProjectionCodeStyle style)
        : base($"The {language} client does not offer a {style} projection API.")
    {
    }

    /// <summary>
    /// Initializes the failure for an unsupported feature of a projection API.
    /// </summary>
    /// <param name="language">The requested language.</param>
    /// <param name="style">The requested style.</param>
    /// <param name="feature">The unsupported feature.</param>
    public ProjectionCodeGenerationNotSupported(ProjectionCodeLanguage language, ProjectionCodeStyle style, string feature)
        : base($"The {language} {style} projection API does not support {feature}.")
    {
    }
}
