// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

using System.Text.Json;
using System.Text.Json.Serialization;
using Cratis.Chronicle.Concepts.Security;

namespace Cratis.Chronicle.Concepts.ExternalServices;

/// <summary>
/// JSON converter for <see cref="ExternalServiceAuthorization"/>.
/// </summary>
public class ExternalServiceAuthorizationJsonConverter : JsonConverter<ExternalServiceAuthorization>
{
    /// <inheritdoc/>
    public override ExternalServiceAuthorization? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.StartObject)
        {
            var jsonDoc = JsonDocument.ParseValue(ref reader);
            var root = jsonDoc.RootElement;

            if (root.TryGetProperty("type", out var typeElement))
            {
                var authType = typeElement.GetString();
                return authType switch
                {
                    "basic" => new BasicAuthorization(
                        root.GetProperty("username").GetString()!,
                        root.GetProperty("password").GetString()!),
                    "bearer" => new BearerTokenAuthorization(
                        root.GetProperty("token").GetString()!),
                    "oauth" => new OAuthAuthorization(
                        root.GetProperty("authority").GetString()!,
                        root.GetProperty("clientId").GetString()!,
                        root.GetProperty("clientSecret").GetString()!)
                    {
                        Scope = root.TryGetProperty("scope", out var scope) ? scope.GetString() ?? string.Empty : string.Empty
                    },
                    "managedIdentity" => new ManagedIdentityAuthorization(
                        root.TryGetProperty("clientId", out var clientId) ? clientId.GetString() ?? string.Empty : string.Empty,
                        root.TryGetProperty("scope", out var managedScope) ? managedScope.GetString() ?? string.Empty : string.Empty),
                    _ => ExternalServiceAuthorization.None
                };
            }
        }

        return ExternalServiceAuthorization.None;
    }

    /// <inheritdoc/>
    public override void Write(Utf8JsonWriter writer, ExternalServiceAuthorization value, JsonSerializerOptions options) =>
        value.Switch(
            basic =>
            {
                writer.WriteStartObject();
                writer.WriteString("type", "basic");
                writer.WriteString("username", basic.Username);
                writer.WriteString("password", basic.Password);
                writer.WriteEndObject();
            },
            bearer =>
            {
                writer.WriteStartObject();
                writer.WriteString("type", "bearer");
                writer.WriteString("token", bearer.Token);
                writer.WriteEndObject();
            },
            oauth =>
            {
                writer.WriteStartObject();
                writer.WriteString("type", "oauth");
                writer.WriteString("authority", oauth.Authority);
                writer.WriteString("clientId", oauth.ClientId);
                writer.WriteString("clientSecret", oauth.ClientSecret);
                writer.WriteString("scope", oauth.Scope);
                writer.WriteEndObject();
            },
            none =>
            {
                writer.WriteStartObject();
                writer.WriteString("type", "none");
                writer.WriteEndObject();
            },
            managedIdentity =>
            {
                writer.WriteStartObject();
                writer.WriteString("type", "managedIdentity");
                writer.WriteString("clientId", managedIdentity.ClientId.Value);
                writer.WriteString("scope", managedIdentity.Scope.Value);
                writer.WriteEndObject();
            });
}
