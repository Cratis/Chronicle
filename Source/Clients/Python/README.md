# Chronicle Python contracts

This project packages the non-idiomatic Python gRPC messages and stubs generated from Chronicle's canonical
`.proto` files. The package is intended for the idiomatic
[`Cratis/Chronicle.Python`](https://github.com/Cratis/Chronicle.Python) client.

Generated modules are build artifacts and must not be edited. Change the Chronicle C# contracts or proto
generator, regenerate the schemas, and build this package again.

## Build locally

From this directory:

```shell
python -m venv .venv
source .venv/bin/activate
python -m pip install -e ".[dev]"
python generate.py --proto-root ../../Kernel/Protobuf
pytest
python build_package.py
```

`build_package.py` refuses to build when generated messages or gRPC stubs are absent.

## Distribution

This package is not published to PyPI. It can be installed straight from this repository; its build hook
(`hatch_build.py`) generates the messages and stubs from the committed `.proto` files while pip builds it:

```shell
python -m pip install "cratis-chronicle-contracts @ git+https://github.com/Cratis/Chronicle@main#subdirectory=Source/Clients/Python"
```

The idiomatic client depends on it this way. In addition, a wheel and sdist built from an exact
release tag are attached to that tag's GitHub release by the *Attach Python Contract Release Assets* workflow, with
`SHA256SUMS` and `provenance.json`. Pin the wheel by URL and hash. See
`Documentation/contributing/clients/python-contract-assets.md`.

This package exposes the generated wire surface. It does not establish support, compatibility, or feature parity
for an idiomatic Python client.
