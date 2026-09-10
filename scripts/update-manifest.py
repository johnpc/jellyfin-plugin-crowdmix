#!/usr/bin/env python3
"""Prepend a new release entry to manifest.json.

Reads the existing manifest from the checkout (git is the source of truth —
the previous manifest is never fetched over the network). Existing entries are
never rewritten: historical targetAbi/checksums are preserved as-is. The new
entry is deduped by version (new wins) and the array is sorted descending by
numeric 4-tuple.

Usage:
    scripts/update-manifest.py --version 0.0.0.6 --checksum <md5-of-zip>

targetAbi is read from build.yaml (single source of truth). If manifest.json
is missing, starts empty with a loud warning; if it is invalid JSON, fails.
"""

import argparse
import datetime
import json
import re
import sys

REPO_URL = "https://github.com/johnpc/jellyfin-plugin-crowdmix"
MANIFEST_PATH = "manifest.json"
BUILD_YAML_PATH = "build.yaml"


def read_target_abi():
    with open(BUILD_YAML_PATH, encoding="utf-8") as f:
        match = re.search(r'^targetAbi:\s*"([^"]+)"', f.read(), re.MULTILINE)
    if not match:
        print(f"ERROR: could not read targetAbi from {BUILD_YAML_PATH}", file=sys.stderr)
        sys.exit(1)
    return match.group(1)


def read_manifest():
    try:
        with open(MANIFEST_PATH, encoding="utf-8") as f:
            manifest = json.load(f)
    except FileNotFoundError:
        print(
            f"WARNING: {MANIFEST_PATH} not found in checkout — starting a NEW EMPTY manifest. "
            "All previously released versions will be missing from it!",
            file=sys.stderr,
        )
        return None
    except json.JSONDecodeError as exc:
        print(f"ERROR: existing {MANIFEST_PATH} is invalid JSON, refusing to release: {exc}", file=sys.stderr)
        sys.exit(1)
    if not isinstance(manifest, list) or len(manifest) != 1:
        print(f"ERROR: existing {MANIFEST_PATH} must be an array with exactly one plugin object", file=sys.stderr)
        sys.exit(1)
    return manifest


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--version", required=True, help="version being released (numeric 4-tuple)")
    parser.add_argument("--checksum", required=True, help="md5 of the built plugin zip")
    args = parser.parse_args()

    manifest = read_manifest()
    if manifest is None:
        manifest = [{
            "guid": "fd98574b-53f4-473d-81e1-ca86cce168bd",
            "name": "CrowdMix",
            "overview": "",
            "description": "",
            "owner": "johnpc",
            "category": "General",
            "versions": [],
        }]
    plugin = manifest[0]

    new_entry = {
        "version": args.version,
        "changelog": f"{REPO_URL}/releases/tag/{args.version}",
        "targetAbi": read_target_abi(),
        "sourceUrl": f"{REPO_URL}/releases/download/{args.version}/jellyfin-plugin-crowdmix-{args.version}.zip",
        "checksum": args.checksum,
        "timestamp": datetime.datetime.now(datetime.timezone.utc).strftime("%Y-%m-%dT%H:%M:%SZ"),
    }

    versions = [v for v in plugin.get("versions", []) if v.get("version") != args.version]
    versions.append(new_entry)
    versions.sort(key=lambda v: tuple(int(p) for p in v["version"].split(".")), reverse=True)
    plugin["versions"] = versions

    with open(MANIFEST_PATH, "w", encoding="utf-8") as f:
        json.dump(manifest, f, indent=2)
        f.write("\n")
    print(f"manifest updated: {len(versions)} version(s), newest {versions[0]['version']}")


if __name__ == "__main__":
    main()
