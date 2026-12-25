#!/usr/bin/env python3
"""Reject wildcard browser origins on credentialed OTLP requests.

Browsers reject a wildcard origin when the collector allows credentials.
A wildcard in the separate allowed_headers field is valid.
"""

from __future__ import annotations

import sys
from pathlib import Path

try:
    import yaml
except ImportError:
    sys.exit("validate-cors-origins.py requires PyYAML (pip install pyyaml).")


def main(path: str) -> int:
    """Return ``0`` if ``path`` has no wildcard ``allowed_origins``, else ``1``.

    Loads the YAML at ``path`` and inspects
    ``receivers.otlp.protocols.http.cors.allowed_origins``. A bare ``"*"`` in
    that list is the violation: it is incompatible with
    ``Access-Control-Allow-Credentials: true`` per the Fetch Standard and is
    prohibited. A missing file (``path`` removed in the staged
    commit) returns ``0`` so the guard does not spuriously fail when the
    overlay is being deleted. Errors are written to stderr; the function never
    raises.
    """
    p = Path(path)
    if not p.exists():
        return 0  # No file to check after deletion.
    cfg = yaml.safe_load(p.read_text())
    origins = (
        cfg.get("receivers", {})
        .get("otlp", {})
        .get("protocols", {})
        .get("http", {})
        .get("cors", {})
        .get("allowed_origins")
        or []
    )
    if "*" in origins:
        sys.stderr.write(
            "ERROR: `allowed_origins` in `{p}` contains a bare \"*\" entry.\n"
            "The collector sets "
            "`Access-Control-Allow-Credentials: true` and browsers reject a "
            "wildcard origin per the CORS spec. List the explicit origin(s) "
            "instead.\n".format(p=p)
        )
        return 1
    return 0


if __name__ == "__main__":
    target = sys.argv[1] if len(sys.argv) > 1 else "infra/otel/otel-collector-config.yaml"
    raise SystemExit(main(target))
