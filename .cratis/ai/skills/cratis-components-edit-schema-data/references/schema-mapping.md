<!-- cratis-ai-managed: skills/cratis-components-edit-schema-data/references/schema-mapping.md -->
# How SchemaEditor maps JSON Schema

SchemaEditor edits a pragmatic authoring subset of JSON Schema; it is not a general-purpose validator. The table layout edits the schema document in place and keeps every keyword it does not show. The tree layout converts the schema into a property tree, edits that, and writes a new schema from it.

## What is edited

- Object `properties` and `required`, array `items`, `type` and `format`.
- Vendor keywords: `x-key` (at most one per object), `x-generated` and `x-concept`. The tree reads and writes all three; the table offers controls only for `required` and `x-key` (when `allowRequired` / `allowKeyProperty` enable them) and preserves `x-concept` and `x-generated` without editing them.
- Not modelled: `null`, boolean schemas, unions and tuples (tuple-valued `items` cannot be edited).
- `$ref` and `definitions` are not resolved, and whether a `$ref` target exists is not checked. A property that only references a definition has no `type` of its own (the tree reads it as text), and the referenced properties cannot be edited through it; `definitions` is kept as it is. Pass the shapes inline when users must edit them. ObjectContentEditor does not resolve references either.

## Types the tree writes and reads

| Property type | Written as |
| --- | --- |
| Text | `type: string` |
| Number | `type: number` |
| Yes or no | `type: boolean` |
| Date | `type: string`, `format: date` |
| Time | `type: string`, `format: time` |
| Unique identifier | `type: string`, `format: uuid` |
| List of text / numbers | `type: array` with string / number `items` |
| Object | `type: object` with `properties` |
| List of objects | `type: array` with object `items` |

Reading is more forgiving: `integer` reads as a number; format `uuid` or `guid` reads as a unique identifier; an unknown or missing `type` reads as text; a list whose items are not numbers or objects reads as a list of text. The table's type list defaults to `DEFAULT_TYPE_FORMATS`: string, string/guid, string/date-time, string/date, string/time, integer, integer/int16, integer/int32, integer/int64, number, number/float, number/double and boolean, plus object and array. It offers the `guid` format while the tree writes `uuid`, so the same concept is written differently per layout: pick one and make the validator accept what you store.

A property left alone is written back as it was read: `integer`, a type array such as `["string", "null"]`, a node without `type` and a format other than `date` and `time` survive until the type is changed.

## What the tree preserves

- Unknown `x-` keywords on every property node and array `items` node, verbatim (`vendorKeywords`, `itemVendorKeywords`).
- Standard keywords it does not model, on a property and its `items`: annotations (`title`, `description`, `$comment`, `deprecated`, `readOnly`, `writeOnly`), value keywords (`default`, `enum`, `const`, `examples`), string, number, list and object constraints, and anything else such as `$ref`, `oneOf` or `if` (`schemaKeywords`, `itemSchemaKeywords`).
- Every root key except `type`, `properties` and `required`, which it rebuilds; root `title`, `definitions` and vendor keywords survive. The conversion helper does the same when given the incoming schema as its base.
- The original order of keywords and of `required` names. Names in `required` without a declared property are dropped.

The original `type`/`format` detail and keyword order are not part of the `Property` shape; they live on the property objects the editor hands out. A host that owns the tree (controlled mode) must keep those objects by reference or change them only through the exported edit helpers. Copying them (spread, structured clone, JSON round trip) loses that detail, and the property is then written from its type alone.

## Changing a type

Choosing the type a property already has keeps everything. Choosing another one keeps only what still applies:

| Keywords | After a type change |
| --- | --- |
| Annotations | Kept |
| Vendor `x-` keywords, `required`, `x-key` | Kept; `required` follows the children |
| Text constraints (`minLength`, `maxLength`, `pattern`, `contentEncoding`, `contentMediaType`) | Kept when the new type is text, date or time |
| Number constraints (`minimum`, `maximum`, `exclusiveMinimum`, `exclusiveMaximum`, `multipleOf`) | Kept when the new type is a number |
| List constraints (`minItems`, `maxItems`, `uniqueItems`, `contains`, `minContains`, `maxContains`) | Kept for any list type; keywords on the items are dropped |
| Object constraints (`minProperties`, `maxProperties`, `additionalProperties`, `patternProperties`, `propertyNames`, `dependentRequired`, `dependentSchemas`, `unevaluatedProperties`) | Kept when the new type is an object |
| Value keywords (`default`, `enum`, `const`, `examples`) | Dropped |
| Type refinements (`integer`, type arrays, other formats) | Dropped |
| Anything else (`$ref`, `allOf`, `oneOf`, `anyOf`, `not`, `if`, `then`, `else`) | Dropped |

The layouts decide "the type" differently. The table reads the JSON `type`: changing between `integer` and `number` keeps `minimum`, `maximum` and the exclusive bounds but drops `multipleOf` and the value keywords, and a type array has no single type, so retyping it drops its constraints. The tree reads the property type: `integer` and `number` are one number type (everything kept), and a nullable type array reads as text, so retyping it drops number constraints. A type change also drops `properties` and `items` that no longer fit. A property's own `x-` keywords survive a type change; its items' `x-` keywords are cleared when the item kind changes, including a change to a non-list type.

Treat the output as authoritative only for the shape the editor supports, and validate it with the application's own validator.
