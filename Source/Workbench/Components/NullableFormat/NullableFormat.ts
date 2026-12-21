// Copyright (c) Cratis. All rights reserved.
// Licensed under the MIT license. See LICENSE file in the project root for full license information.

import type { Json, JsonSchema } from '@cratis/components/types';

type SchemaProperty = NonNullable<JsonSchema['properties']>[string];

const NullableSuffix = '?';

/**
 * Whether a schema `format` marks the property as nullable: a trailing `?` such as `date-time?`,
 * or a bare `?` for a nullable property that has no format of its own.
 * @param format The schema format, if any.
 * @returns True if the format carries the nullable marker.
 */
export const isNullableFormat = (format?: string): boolean => format?.endsWith(NullableSuffix) ?? false;

/**
 * Strips the nullable marker from a schema `format`, so it can be matched against known formats.
 * @param format The schema format, if any.
 * @returns The format without the marker, or undefined when nothing but the marker was there.
 */
export const baseFormat = (format?: string): string | undefined => {
    if (!format) return undefined;
    const base = isNullableFormat(format) ? format.slice(0, -NullableSuffix.length) : format;
    return base === '' ? undefined : base;
};

const isEmpty = (value: Json | undefined) => value === null || value === undefined || value === '';

/**
 * Whether the value of a property can be left out or null, given its schema.
 * @param property The property schema.
 * @returns True if null or omission is accepted.
 */
export const acceptsNull = (property: SchemaProperty): boolean => isNullableFormat(property.format);

/**
 * Whether any property that is not nullable is missing a value.
 * @param content The event content.
 * @param schema The event schema.
 * @returns True if a required (non nullable) property is empty.
 */
export const hasMissingRequiredValue = (content: Record<string, Json>, schema: JsonSchema): boolean =>
    Object.entries(schema.properties ?? {}).some(([name, property]) => !acceptsNull(property) && isEmpty(content[name]));

/**
 * Whether any nullable property is currently empty.
 * @param content The event content.
 * @param schema The event schema.
 * @returns True if a nullable property is null or omitted.
 */
export const hasEmptyNullableValue = (content: Record<string, Json>, schema: JsonSchema): boolean =>
    Object.entries(schema.properties ?? {}).some(([name, property]) => acceptsNull(property) && isEmpty(content[name]));

const isInvalidString = (value: string, format?: string): boolean => {
    switch (baseFormat(format)) {
        case 'email':
            return !/^[^\s@]+@[^\s@]+\.[^\s@]+$/.test(value);
        case 'uri':
            return !/^https?:\/\/.+/.test(value);
        default:
            return false;
    }
};

const isInvalidProvidedValue = (value: Json | undefined, property: SchemaProperty): boolean => {
    if (isEmpty(value)) return false;
    if (property.type === 'string' && typeof value === 'string') return isInvalidString(value, property.format);
    if (property.type === 'number' || property.type === 'integer') return isNaN(Number(value));
    return false;
};

/**
 * Whether any provided value fails the editor's value checks: an email or uri format, or a number that is not one.
 * The object content editor reports one verdict for all fields and counts an empty nullable value as an error,
 * so when a nullable value is left empty this is what keeps the errors of the values that were provided.
 * @param content The event content.
 * @param schema The event schema.
 * @returns True if a provided value is invalid for its property.
 */
export const hasInvalidProvidedValue = (content: Record<string, Json>, schema: JsonSchema): boolean =>
    Object.entries(schema.properties ?? {}).some(([name, property]) => isInvalidProvidedValue(content[name], property));

/**
 * Leaves out the nullable properties that have no value.
 * @param content The event content.
 * @param schema The event schema.
 * @returns The content without empty nullable properties.
 */
export const omitEmptyNullableValues = (content: Record<string, Json>, schema: JsonSchema): Record<string, Json> =>
    Object.fromEntries(Object.entries(content).filter(([name, value]) => {
        const property = schema.properties?.[name];
        return !(property && acceptsNull(property) && isEmpty(value));
    }));

/**
 * Strips the nullable marker from every property format, so editors pick the editor for the base format.
 * @param schema The schema as registered.
 * @returns A copy of the schema with the markers removed.
 */
export const stripNullableFormats = (schema: JsonSchema): JsonSchema => {
    if (!schema.properties) return schema;
    const properties = Object.fromEntries(Object.entries(schema.properties).map(([name, property]) => {
        if (!isNullableFormat(property.format)) return [name, property];
        const { format: _format, ...rest } = property;
        const base = baseFormat(property.format);
        return [name, base ? { ...rest, format: base } : rest];
    }));
    return { ...schema, properties };
};

/**
 * Puts the nullable marker back on the properties of an edited schema that carried it in the original.
 * @param edited The schema after editing, built from the stripped schema.
 * @param original The schema as registered.
 * @returns The edited schema with the markers restored where the format is unchanged.
 */
export const restoreNullableFormats = (edited: JsonSchema, original: JsonSchema): JsonSchema => {
    if (!edited.properties) return edited;
    const properties = Object.fromEntries(Object.entries(edited.properties).map(([name, property]) => {
        const registered = original.properties?.[name];
        if (!registered || !isNullableFormat(registered.format) || baseFormat(registered.format) !== property.format) return [name, property];
        return [name, { ...property, format: registered.format }];
    }));
    return { ...edited, properties };
};

/**
 * Shows nullable properties as their base type or format followed by the marker, for a read-only view.
 * A bare marker keeps the registered type, so `string` is shown as `string?`.
 * @param schema The schema as registered.
 * @returns A copy of the schema where each nullable property's format reads as the base type with the marker.
 */
export const markNullableFormatsForDisplay = (schema: JsonSchema): JsonSchema => {
    if (!schema.properties) return schema;
    const properties = Object.fromEntries(Object.entries(schema.properties).map(([name, property]) => {
        if (!isNullableFormat(property.format)) return [name, property];
        return [name, { ...property, format: `${baseFormat(property.format) ?? property.type ?? 'string'}${NullableSuffix}` }];
    }));
    return { ...schema, properties };
};
