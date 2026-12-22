#!/usr/bin/env python3
"""What the public repository needs so that installed launchers see a finished ChronoClash build: the signed release list, checked.

    python remix/tools/beta_release.py --build <build.ps1's folder> --keys <folder> --seq N --out <new folder>

Nothing is uploaded. --keys holds root.pub, signing.pub and signing.key (`tool keygen` of installer/SoloStone.Launcher.Tests), stays outside
every repository, and its private files are never printed or copied. --seq is one more than the last list published.
The new folder gets release-manifest.json and its signature (for the repository's main branch) and the zip and setup (for release v<version>).
"""
import argparse
import hashlib
import json
import os
import shutil
import subprocess
import sys
from pathlib import Path

REPO = Path(__file__).resolve().parents[2]
TESTS = REPO / "installer" / "SoloStone.Launcher.Tests"


def tool(dotnet, *args):
    done = subprocess.run([dotnet, "run", "--project", str(TESTS), "-c", "Release", "-p:NuGetAudit=false", "--", "tool", *map(str, args)],
                          capture_output=True, text=True, encoding="utf-8", errors="replace")
    if done.returncode:
        sys.exit("%s failed: %s" % (args[0], (done.stderr or done.stdout).strip()[-400:]))
    return done.stdout.strip().splitlines()[-1] if done.stdout.strip() else ""


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    for name in ("--build", "--keys", "--out"):
        parser.add_argument(name, required=True, type=Path)
    parser.add_argument("--seq", required=True, type=int)
    parser.add_argument("--dotnet", default=os.environ.get("DOTNET", "dotnet"))
    args = parser.parse_args()
    if args.out.exists():
        sys.exit("The folder already exists: " + str(args.out))
    if REPO in [args.keys.resolve(), *args.keys.resolve().parents]:
        sys.exit("The keys may not be inside the repository")
    result = json.loads((args.build / "build-result.json").read_text(encoding="ascii"))
    zipped = args.build / result["zip"]["name"]
    digest = hashlib.sha256(zipped.read_bytes()).hexdigest()
    if result["hookBuild"] or digest.lower() != result["zip"]["sha256"].lower():
        sys.exit("The zip is not the one this build made, or it is a test build")
    args.out.mkdir(parents=True)
    # Without testedClients the launcher goes by the versions compiled into it.
    manifest = {"schema": 1, "seq": args.seq, "latest": {"version": result["version"], "saveSchema": result["saveSchema"],
                "asset": {"name": zipped.name, "size": zipped.stat().st_size, "sha256": digest}}, "testedClients": [], "knownBad": []}
    listed = args.out / "release-manifest.json"
    listed.write_text(json.dumps(manifest, indent=2) + "\n", encoding="ascii", newline="\n")
    print(tool(args.dotnet, "check-manifest", listed))
    comment = "file:release-manifest.json seq:%d" % args.seq
    tool(args.dotnet, "sign", args.keys / "signing.key", listed, comment)
    public = (args.keys / "signing.pub").read_text(encoding="ascii").strip()
    if tool(args.dotnet, "verify", listed, str(listed) + ".minisig", public) != comment:
        sys.exit("The signature does not hold")
    for name in [zipped.name] + ([result["setup"]["name"]] if "setup" in result else []):
        shutil.copyfile(args.build / name, args.out / name)
    print("Ready for release v%s: %s" % (result["version"], args.out))


if __name__ == "__main__":
    main()
