# Copyright (c) Cratis. All rights reserved.
# Licensed under the MIT license. See LICENSE file in the project root for full license information.

"""Hatch build hook that generates the contracts when they are absent.

This lets the package be installed straight from the Chronicle repository, for example
``pip install "cratis-chronicle-contracts @ git+https://github.com/Cratis/Chronicle@main#subdirectory=Source/Clients/Python"``.
The committed ``.proto`` files under ``Source/Kernel/Protobuf`` are the input, exactly as for the release workflow.
When the generated modules already exist (the release workflow runs ``generate.py`` first) nothing is regenerated.
"""

from __future__ import annotations

import sys
from pathlib import Path
from typing import Any

from hatchling.builders.hooks.plugin.interface import BuildHookInterface

ROOT = Path(__file__).parent
PACKAGE_ROOT = ROOT / "src" / "cratis_chronicle_contracts"
PROTO_ROOT = ROOT.parent.parent / "Kernel" / "Protobuf"


class GenerateContractsHook(BuildHookInterface):  # type: ignore[type-arg]
    PLUGIN_NAME = "generate-contracts"

    def initialize(self, version: str, build_data: dict[str, Any]) -> None:
        if any(PACKAGE_ROOT.glob("*_pb2_grpc.py")):
            return
        if not PROTO_ROOT.is_dir():
            # An sdist built from a release carries the generated modules, so this only happens for a broken tree.
            raise RuntimeError(f"Generated contracts are missing and no proto files were found at {PROTO_ROOT}")

        sys.path.insert(0, str(ROOT))
        try:
            from generate import generate
        finally:
            sys.path.pop(0)
        generate(PROTO_ROOT)
