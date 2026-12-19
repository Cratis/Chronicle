// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Reflection;
using DotNet.Testcontainers.Configurations;

namespace Cratis.Chronicle.Integration;

/// <summary>
/// Resolves the local kernel image the integration suites run, matching the image this build produced.
/// </summary>
internal static class LocalKernelImage
{
    /// <summary>
    /// The assembly metadata key the build stamps with the image name (see Integration/LocalImage.props).
    /// </summary>
    public const string MetadataKey = "Cratis.Chronicle.LocalImage";

    /// <summary>
    /// Gets the image to run: CRATIS_CHRONICLE_LOCAL_IMAGE when set, otherwise the name stamped at build time.
    /// </summary>
    /// <exception cref="InvalidOperationException">Neither the environment variable nor the build stamp names an image.</exception>
    public static string Name =>
        Environment.GetEnvironmentVariable("CRATIS_CHRONICLE_LOCAL_IMAGE") is { Length: > 0 } image
            ? image
            : typeof(LocalKernelImage).Assembly
                .GetCustomAttributes<AssemblyMetadataAttribute>()
                .FirstOrDefault(attribute => attribute.Key == MetadataKey)?.Value
                ?? throw new InvalidOperationException(
                    "No local kernel image is stamped on this assembly. Build through Integration/LocalImage.props or set CRATIS_CHRONICLE_LOCAL_IMAGE.");

    /// <summary>
    /// Describes the image, by id and creation time, for the test log. Never throws.
    /// </summary>
    /// <param name="image">The image to describe.</param>
    /// <param name="cancellationToken">Cancels the inspection.</param>
    /// <returns>The description.</returns>
    public static async Task<string> Describe(string image, CancellationToken cancellationToken)
    {
        try
        {
            using var client = TestcontainersSettings.OS.DockerEndpointAuthConfig.GetDockerClientBuilder(Guid.NewGuid()).Build();
            var inspected = await client.Images.InspectImageAsync(image, cancellationToken);
            return $"Kernel image {image}: id {inspected.ID}, created {inspected.Created:O}";
        }
        catch (Exception error) when (error is not OperationCanceledException)
        {
            return $"Kernel image {image}: could not be inspected ({error.Message})";
        }
    }
}
