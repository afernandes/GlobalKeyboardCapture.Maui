"""Validate explicit opt-in before auth and physical models before testing."""
import json
import os
import sys
from pathlib import Path


def validate(settings, catalog=None):
    if settings.get("ENABLED") != "true":
        raise ValueError("FIREBASE_TEST_LAB_ENABLED must be explicitly set to true")
    for key in ("PROJECT", "PROVIDER", "ACCOUNT", "BUCKET", "FIRST", "SECOND"):
        if not settings.get(key, "").strip():
            raise ValueError(f"Missing device farm setting {key}")
    if not settings["BUCKET"].startswith("gs://") or not settings["BUCKET"][5:]:
        raise ValueError("Expected a gs:// results bucket")
    specs = [dict(pair.split("=", 1) for pair in settings[k].split(",")) for k in ("FIRST", "SECOND")]
    for key in ("model", "version"):
        if len({s.get(key) for s in specs if s.get(key)}) != 2:
            raise ValueError(f"Select two distinct {key} values")
    if catalog is None:
        return
    manufacturers = set()
    for spec in specs:
        model = next((m for m in catalog if m["id"] == spec["model"]), None)
        if not model or model.get("form") != "PHYSICAL" or spec["version"] not in model["supportedVersionIds"]:
            raise ValueError("Requested physical model/version is unavailable")
        manufacturers.add(model["manufacturer"].casefold())
    if len(manufacturers) != 2:
        raise ValueError("Select two manufacturers")


if __name__ == "__main__":
    validate(os.environ, json.loads(Path(sys.argv[1]).read_text()) if len(sys.argv) > 1 else None)
