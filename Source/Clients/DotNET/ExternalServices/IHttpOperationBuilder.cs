// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

namespace Cratis.Chronicle.ExternalServices;

/// <summary>
/// Defines a builder for the details of an HTTP operation of an external service.
/// </summary>
public interface IHttpOperationBuilder
{
    /// <summary>
    /// States that repeating the operation leaves the same result: the service honors the idempotency key Chronicle sends, or the write is naturally repeatable.
    /// This overrides what the verb implies, such as for a POST.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support stating idempotency.</exception>
    IHttpOperationBuilder Idempotent() =>
        throw new NotSupportedException("This builder does not support stating idempotency.");

    /// <summary>
    /// States that repeating the operation can change the result again, such as a PUT that appends. This overrides what the verb implies.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    /// <exception cref="NotSupportedException">The builder does not support stating idempotency.</exception>
    IHttpOperationBuilder NotIdempotent() =>
        throw new NotSupportedException("This builder does not support stating idempotency.");

    /// <summary>
    /// Adds a header sent with every call of the operation, in addition to the headers of the service.
    /// </summary>
    /// <param name="key">The header key.</param>
    /// <param name="value">The header value.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithHeader(string key, string value);

    /// <summary>
    /// Sends no request body. Without this the read model is sent as JSON in the shape the service expects.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithoutBody();

    /// <summary>
    /// Sends a JSON Patch (RFC 6902) of what differs between the state the service holds and the desired state, instead of the read model.
    /// Only the top level properties are compared. Use it with an HTTP verb such as PATCH.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithPatchBody();

    /// <summary>
    /// Sends a JSON Merge Patch (RFC 7386) of what differs between the state the service holds and the desired state, instead of the read model.
    /// </summary>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithMergePatchBody();

    /// <summary>
    /// Sends a read model property under another name in the request body.
    /// </summary>
    /// <param name="serviceName">The name the service expects.</param>
    /// <param name="readModelProperty">The name of the read model property.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder RenameProperty(string serviceName, string readModelProperty);

    /// <summary>
    /// Leaves a read model property out of the request body, such as one the service owns.
    /// </summary>
    /// <param name="readModelProperty">The name of the read model property.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder OmitProperty(string readModelProperty);

    /// <summary>
    /// Adds a property with a fixed value to the request body.
    /// </summary>
    /// <param name="serviceName">The name the service expects.</param>
    /// <param name="value">The value.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithValue(string serviceName, string value);

    /// <summary>
    /// Sends a header whose value is a stored secret. The secret is stored with <see cref="Secrets.ISecrets"/>; the kernel resolves it when
    /// the request is built, and it is never put in an event, a read model or a log.
    /// </summary>
    /// <param name="key">The header key.</param>
    /// <param name="secretName">The name of the stored secret. It can hold <c language="csharp">{key}</c>, or a part of a composite key, such as <c language="csharp">customer-{key}-token</c>, so each instance uses its own secret.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithSecretHeader(string key, string secretName);

    /// <summary>
    /// Adds a property to the request body whose value is a stored secret. The secret is stored with <see cref="Secrets.ISecrets"/>; the kernel
    /// resolves it when the request is built, and it is never put in an event, a read model or a log.
    /// </summary>
    /// <param name="serviceName">The name the service expects.</param>
    /// <param name="secretName">The name of the stored secret. It can hold <c language="csharp">{key}</c>, or a part of a composite key, so each instance uses its own secret.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder WithSecretValue(string serviceName, string secretName);

    /// <summary>
    /// Says where in the response the instance is, or the list that holds it, as a dot separated path such as <c language="csharp">items</c>.
    /// </summary>
    /// <param name="path">The path in the response.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder SelectFromResponse(string path);

    /// <summary>
    /// Picks the instance out of a list in the response: the item whose property equals the value. The value is text or a placeholder such as
    /// <c language="csharp">{member}</c> for a part of the key. When no item matches, the instance is absent.
    /// </summary>
    /// <param name="responseProperty">The property of the items in the response.</param>
    /// <param name="valueOrPlaceholder">The value, or a placeholder.</param>
    /// <returns>The builder continuation.</returns>
    IHttpOperationBuilder MatchResponse(string responseProperty, string valueOrPlaceholder);
}
