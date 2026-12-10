#!/usr/bin/env python3
# Copyright (c) PinataLabs.
# Licensed under the Apache License, Version 2.0.
"""Fetches HarfBuzz's shaping test suites into tests/HarfBuzzShapingData.

Usage (from the repository root, Python 3.9 or later, with network access):

    python tests/tools/fetch_harfbuzz_shaping_tests.py

The script downloads the source archive of the HarfBuzz tag below and extracts test/shape/README.md, COPYING and the
three suites under test/shape/data: in-house, aots and text-rendering-tests. Each suite has a tests folder of .tests
files and a fonts folder. HarfBuzzShapingSuiteTests reads them.

The folder is not committed: the in-house fonts come from many sources and their licences are not checked one by
one. The script writes VERSION last, so a run that stops part way leaves no VERSION and the next run starts again.
A run with VERSION already at the tag does nothing.
"""

import io
import os
import shutil
import sys
import tarfile
import urllib.request

HARFBUZZ_VERSION = "15.0.0"
URL = f"https://codeload.github.com/harfbuzz/harfbuzz/tar.gz/refs/tags/{HARFBUZZ_VERSION}"
SUITES = ("in-house", "aots", "text-rendering-tests")

ROOT = os.path.normpath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", ".."))
OUTPUT = os.path.join(ROOT, "tests", "HarfBuzzShapingData")
VERSION_FILE = os.path.join(OUTPUT, "VERSION")


def wanted(path):
    """Gives the path under OUTPUT for a member of the archive, or None to skip it."""
    parts = path.split("/", 1)
    if len(parts) < 2:
        return None
    rest = parts[1]
    if rest in ("COPYING", "test/shape/README.md"):
        return os.path.basename(rest)
    for suite in SUITES:
        prefix = f"test/shape/data/{suite}/"
        if rest.startswith(prefix):
            return f"{suite}/{rest[len(prefix):]}"
    return None


def main():
    if os.path.exists(VERSION_FILE):
        with open(VERSION_FILE, encoding="utf-8") as file:
            if file.read().strip() == HARFBUZZ_VERSION:
                print(f"{OUTPUT} already has HarfBuzz {HARFBUZZ_VERSION}")
                return 0

    if os.path.exists(OUTPUT):
        shutil.rmtree(OUTPUT)

    print(f"Downloading {URL}")
    with urllib.request.urlopen(URL) as response:
        archive = response.read()

    count = 0
    with tarfile.open(fileobj=io.BytesIO(archive), mode="r:gz") as tar:
        for member in tar:
            if not member.isfile():
                continue
            relative = wanted(member.name)
            if relative is None or ".." in relative.split("/"):
                continue
            target = os.path.join(OUTPUT, *relative.split("/"))
            os.makedirs(os.path.dirname(target), exist_ok=True)
            with tar.extractfile(member) as source, open(target, "wb") as destination:
                shutil.copyfileobj(source, destination)
            count += 1

    for suite in SUITES:
        if not os.path.isdir(os.path.join(OUTPUT, suite, "tests")):
            print(f"The archive has no test/shape/data/{suite}/tests", file=sys.stderr)
            return 1

    with open(VERSION_FILE, "w", encoding="utf-8", newline="\n") as file:
        file.write(HARFBUZZ_VERSION + "\n")
    print(f"Wrote {count} files to {OUTPUT}")
    return 0


if __name__ == "__main__":
    sys.exit(main())
