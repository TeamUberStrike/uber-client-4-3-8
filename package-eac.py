#!/usr/bin/env python3
"""Turn a 64-bit Windows build into an Easy Anti-Cheat package: add the EAC launcher, sign, verify, zip.

  ./package-eac.py --keys <folder with base_private.key and base_public.cer> --out <new folder>

Every change to a file after signing breaks the package: run this script again. The private key is never copied.
"""
import argparse
import json
import re
import shutil
import subprocess
import sys
import tempfile
from pathlib import Path

ROOT = Path(__file__).resolve().parent / "UberStrike.Unity"
SDK = ROOT.parent / "References/EOS"  # submodule with Epic's launcher and signing tool
EXE = "UberStrike.exe"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--build", type=Path, default=ROOT / "Latest/Windows64Standalone")
    p.add_argument("--keys", type=Path, required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--realtime", help="dev only: pin the realtime server (Cloudflare tunnel URL)")
    p.add_argument("--login-token", action="store_true", help="with --realtime: log in with the signed token of the web service (server with UBER_DEV_AUTH=false)")
    p.add_argument("--webservice", help="dev only: web service base URL (Cloudflare tunnel URL)")
    a = p.parse_args()
    if a.login_token and not a.realtime:
        p.error("--login-token needs --realtime")

    config_path = a.build / "UberStrike_Data/StreamingAssets/eos-config.json"
    if not config_path.is_file():
        sys.exit(f"{config_path} is missing, make the build first (README.md)")
    if a.out.exists():
        sys.exit(f"{a.out} exists already, choose a new folder")
    config = json.loads(config_path.read_text())
    try:
        package(a, config)
    except BaseException:
        shutil.rmtree(a.out, ignore_errors=True)  # an unsigned folder must not look like a package
        raise


def package(a, config):
    shutil.copytree(a.build, a.out)
    shutil.copytree(SDK / "PlatformSpecificAssets~/EOS/Windows", a.out, dirs_exist_ok=True)
    (a.out / "EACLauncher.exe").rename(a.out / "start_protected_game.exe")

    settings_path = a.out / "EasyAntiCheat/Settings.json"
    settings = json.loads(settings_path.read_text())
    settings.update(title="UberStrike", executable=EXE, productid=config["productId"],
                    sandboxid=config["sandboxId"], deploymentid=config["deploymentId"])
    settings_path.write_text(json.dumps(settings, indent=1))

    if a.realtime:
        (a.out / "UberStrike_Data/StreamingAssets/nakama.json").write_text(
            json.dumps({"devAuth": not a.login_token, "endpoint": a.realtime.rstrip("/")}))
    if a.webservice:
        xml = a.out / "UberStrike_Data/UberStrike.xml"
        text, n = re.subn(r'WebServiceBaseUrl="[^"]*"', f'WebServiceBaseUrl="{a.webservice.rstrip("/")}/"', xml.read_text())
        if n != 1:
            sys.exit("WebServiceBaseUrl not found in UberStrike.xml")
        xml.write_text(text)

    # Unity writes to MonoBleedingEdge/etc at run time; Epic's default names the old Mono folder
    cfg = (SDK / "bin~/EAC/Windows/anticheat_integritytool.cfg").read_text().replace(r'"Mono\\etc"', r'"MonoBleedingEdge\\etc"')
    if "MonoBleedingEdge" not in cfg:
        sys.exit("anticheat_integritytool.cfg changed: the Mono folder is not excluded")
    with tempfile.TemporaryDirectory() as tmp:
        # a copy: the file in the submodule is not executable
        tool = Path(shutil.copy(SDK / "bin~/EAC" / ("Windows/anticheat_integritytool.exe" if sys.platform == "win32" else "Linux/anticheat_integritytool"), tmp))
        tool.chmod(0o755)
        cfg_path = Path(tmp) / "integrity.cfg"
        cfg_path.write_text(cfg)
        run(tool, "-productid", config["productId"], "-inkey", a.keys / "base_private.key",
            "-incert", a.keys / "base_public.cer", "-target_game_dir", a.out, cfg_path)
        run(tool, "-productid", config["productId"], "verify", a.out)

    archive = shutil.make_archive(str(a.out), "zip", a.out.parent, a.out.name)
    print(f"package: {archive}")


def run(*cmd):
    r = subprocess.run([str(c) for c in cmd], capture_output=True, text=True)
    if r.returncode:
        sys.exit(f"{Path(cmd[0]).name} failed ({r.returncode}):\n{r.stdout}{r.stderr}")


if __name__ == "__main__":
    main()
