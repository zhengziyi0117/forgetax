#!/usr/bin/env python3
"""Phone-speaker spectral verification for ForgeTax workshop audio assets.

Reuses the gates from generate_forge_audio.verify_assets — run after regenerating
or as a CI-style check without rewriting media.
"""

from __future__ import annotations

import sys
from pathlib import Path

# Allow `python tools/verify_forge_audio.py` from repo root.
sys.path.insert(0, str(Path(__file__).resolve().parent))

from generate_forge_audio import RESOURCES_DIR, verify_assets  # noqa: E402


def main() -> int:
    if not RESOURCES_DIR.is_dir():
        print(f"Missing audio folder: {RESOURCES_DIR}", file=sys.stderr)
        return 1
    return verify_assets(RESOURCES_DIR)


if __name__ == "__main__":
    raise SystemExit(main())
