#!/usr/bin/env python3
"""Validate the Jellyfin plugin repository manifest.

Usage:
    scripts/validate-manifest.py manifest.json
    scripts/validate-manifest.py manifest.json --new-version 0.0.0.6 --zip plugin.zip

The optional --new-version/--zip pair additionally asserts that the newest
manifest entry matches the tag being released and that its checksum equals
the md5 of the built zip.
"""

import argparse
import hashlib
import json
import re
import sys

EXPECTED_GUID = "fd98574b-53f4-473d-81e1-ca86cce168bd"
REQUIRED_TOP_LEVEL = ["guid", "name", "overview", "description", "owner", "category", "versions"]
REQUIRED_VERSION_FIELDS = ["version", "targetAbi", "sourceUrl", "checksum", "timestamp", "changelog"]
CHECKSUM_RE = re.compile(r"^[a-f0-9]{32}$")
TIMESTAMP_RE = re.compile(r"^\d{4}-\d{2}-\d{2}T\d{2}:\d{2}:\d{2}Z$")
VERSION_RE = re.compile(r"^\d+\.\d+\.\d+\.\d+$")


def fail(msg):
    print(f"MANIFEST INVALID: {msg}", file=sys.stderr)
    sys.exit(1)


def version_tuple(version):
    return tuple(int(part) for part in version.split("."))


def validate(manifest_path, new_version=None, zip_path=None):
    try:
        with open(manifest_path, encoding="utf-8") as f:
            manifest = json.load(f)
    except FileNotFoundError:
        fail(f"{manifest_path} does not exist")
    except json.JSONDecodeError as exc:
        fail(f"{manifest_path} is not valid JSON: {exc}")

    if not isinstance(manifest, list) or len(manifest) != 1:
        fail("manifest must be a JSON array containing exactly one plugin object")
    plugin = manifest[0]

    for field in REQUIRED_TOP_LEVEL:
        if field not in plugin:
            fail(f"missing required top-level field '{field}'")
    if plugin["guid"] != EXPECTED_GUID:
        fail(f"guid is '{plugin['guid']}', expected '{EXPECTED_GUID}'")

    versions = plugin["versions"]
    if not isinstance(versions, list) or not versions:
        fail("'versions' must be a non-empty array")

    tuples = []
    for i, entry in enumerate(versions):
        for field in REQUIRED_VERSION_FIELDS:
            if not entry.get(field):
                fail(f"versions[{i}] missing required field '{field}'")
        if not VERSION_RE.match(entry["version"]):
            fail(f"versions[{i}] version '{entry['version']}' is not a numeric 4-tuple")
        if not CHECKSUM_RE.match(entry["checksum"]):
            fail(f"versions[{i}] checksum '{entry['checksum']}' is not a lowercase md5 hex digest")
        if not TIMESTAMP_RE.match(entry["timestamp"]):
            fail(f"versions[{i}] timestamp '{entry['timestamp']}' is not ISO-8601 UTC (...Z)")
        tuples.append(version_tuple(entry["version"]))

    for prev, cur in zip(tuples, tuples[1:]):
        if prev <= cur:
            fail(f"versions not strictly descending: {prev} followed by {cur}")

    if new_version is not None:
        newest = versions[0]
        if newest["version"] != new_version:
            fail(f"newest entry is '{newest['version']}', expected released tag '{new_version}'")
        with open(zip_path, "rb") as f:
            md5 = hashlib.md5(f.read()).hexdigest()
        if newest["checksum"] != md5:
            fail(f"newest entry checksum '{newest['checksum']}' != md5 of {zip_path} ('{md5}')")

    print(f"manifest OK: {len(versions)} version(s), newest {versions[0]['version']}")


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("manifest", help="path to manifest.json")
    parser.add_argument("--new-version", help="tag being released; must match the newest entry")
    parser.add_argument("--zip", help="built plugin zip; md5 must match the newest entry")
    args = parser.parse_args()
    if bool(args.new_version) != bool(args.zip):
        parser.error("--new-version and --zip must be used together")
    validate(args.manifest, args.new_version, args.zip)


if __name__ == "__main__":
    main()
