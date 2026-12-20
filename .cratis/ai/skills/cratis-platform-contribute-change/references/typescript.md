<!-- cratis-ai-managed: skills/cratis-platform-contribute-change/references/typescript.md -->
# Contribute to the TypeScript SDKs

## Entry checks

- **Chronicle.TypeScript** owns the Node client and its consumer behavior. Install dependencies with `yarn install`, then use `yarn build` and `yarn test`. Use `yarn ci` for the full build and standard-type, native and client test lanes.
- **Arc.TypeScript** owns the Node server implementation and generated-proxy compatibility. Use `yarn build` and `yarn test` for a narrow loop; `yarn ci` runs artifacts, quality, tests, specs and documentation. Prove the changed HTTP behavior against Arc's published frontend client. Do not ship a replacement runtime from the server repo or remove a deliberate safety difference to match the .NET implementation. Leave publication to the product's merge and release process.

For a changed command rejection, exercise the HTTP contract, then assert the result a caller sees through the frontend client. If only the unit check passes, report wire behavior as unverified and run the contract boundary before updating the parity claim.

## Documentation gates

- **Chronicle.TypeScript** - run `validate-client-snippets.py` in the Documentation folder with Python when client snippets or their dependencies change.
- **Arc.TypeScript** - `yarn ci:docs` lints Markdown and validates both compiled snippets and page examples, among its release and documentation checks.
