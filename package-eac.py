#!/usr/bin/env python3
"""Turn a 64-bit Windows build into an Easy Anti-Cheat package: add the EAC launcher, sign, verify, zip.

  ./package-eac.py --tools <eac tools> --keys <dir with base_private.key + base_public.cer> --out <new folder>

--tools: folder with the unpacked zips of the EOS SDK (SDK/Tools): win/dist, win/devtools/anticheat_integritytool.cfg
         and devtools of this system (linux/devtools or win/devtools).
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
EXE = "UberStrike.exe"


def main():
    p = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    p.add_argument("--build", type=Path, default=ROOT / "Latest/Windows64Standalone")
    p.add_argument("--tools", type=Path, required=True)
    p.add_argument("--keys", type=Path, required=True)
    p.add_argument("--out", type=Path, required=True)
    p.add_argument("--realtime", help="dev only: pin the realtime server (Cloudflare tunnel URL)")
    p.add_argument("--login-token", action="store_true", help="with --realtime: log in with the signed token of the web service (server with UBER_DEV_AUTH=false)")
    p.add_argument("--webservice", help="dev only: web service base URL (Cloudflare tunnel URL)")
    a = p.parse_args()
    if a.login_token and not a.realtime:
        p.error("--login-token needs --realtime")

    data = a.build / "UberStrike_Data"
    config_path = data / "StreamingAssets/eos-config.json"
    if not (a.build / EXE).is_file():
        sys.exit(f"no build in {a.build}")
    if not config_path.is_file():
        sys.exit("the build has no StreamingAssets/eos-config.json, see README.md")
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
    shutil.copytree(a.tools / "win/dist", a.out, dirs_exist_ok=True)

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

    windows = sys.platform == "win32"
    tool = a.tools / ("win" if windows else "linux") / "devtools" / ("anticheat_integritytool.exe" if windows else "anticheat_integritytool")
    # Unity writes to MonoBleedingEdge/etc at run time; Epic's default names the old Mono folder
    cfg = (a.tools / "win/devtools/anticheat_integritytool.cfg").read_text().replace(r'"Mono\\etc"', r'"MonoBleedingEdge\\etc"')
    if "MonoBleedingEdge" not in cfg:
        sys.exit("anticheat_integritytool.cfg changed: the Mono folder is not excluded")
    with tempfile.TemporaryDirectory() as tmp:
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
