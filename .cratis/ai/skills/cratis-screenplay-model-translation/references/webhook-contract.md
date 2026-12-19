<!-- cratis-ai-managed: skills/cratis-screenplay-model-translation/references/webhook-contract.md -->
# Contract of an inbound webhook

Use this when an inbound translation captures records with `source webhook`.

## Verify the provider before capture

The adapter that receives the request verifies the provider's own signature or shared secret before it hands a record to the capture. A provider cannot obtain an application user token, so never ask for one.

`source webhook` and `path` describe the source. They do not enforce the signature check, the ownership check or the payload shape. Each of those is a requirement on the adapter, with a negative case that asserts no append.

## Publish the endpoint contract

The provider's integrator cannot read this codebase. Write the contract of the endpoint for that reader:

- **Path.** The route named by `path` in the capture.
- **Payload.** Exactly the fields the capture's record declares, with their types and which are required. Take examples from the model only; never invent one.
- **Authentication.** The name of the signature header or the shared secret the provider sends.
- **Responses.** One for an accepted record, one for a duplicate delivery and one for each refusal. Answer a duplicate delivery as already handled.

Keep the provider's occurrence or delivery id as the retry identity. A new id for each delivery defeats deduplication.

Keep the contract in the slice's `documentation` block, so it changes with the model.
