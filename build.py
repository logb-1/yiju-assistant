"""Compile the standalone Windows assistant with the local .NET Framework compiler."""
import argparse
import os
from pathlib import Path
import subprocess

ROOT = Path(__file__).resolve().parent


def build():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("--test", action="store_true", help="run checks with synthetic shop images")
    args = parser.parse_args()
    framework = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
    kits = Path(os.environ["ProgramFiles(x86)"]) / "Windows Kits/10/UnionMetadata"
    versions = list(kits.glob("10.0.*/Windows.winmd"))
    if not versions:
        raise SystemExit("Windows SDK Windows.winmd missing")
    metadata = max(versions, key=lambda p: tuple(map(int, p.parent.name.split("."))))
    options = [
        str(framework / "csc.exe"), "/nologo", "/codepage:65001", "/optimize+",
        f"/r:{metadata}", f"/r:{framework / 'System.Runtime.WindowsRuntime.dll'}",
        "/r:System.Runtime.dll", "/r:System.Runtime.InteropServices.WindowsRuntime.dll",
        "/r:System.Threading.Tasks.dll", "/r:System.Web.Extensions.dll",
        "/resource:data\\season.json,season.json",
    ]

    def compile_target(target, entry, kind):
        command = options + [f"/target:{kind}", f"/out:{target}",
                             r"src\Logic.cs", r"src\Scanner.cs", entry]
        subprocess.run(command, cwd=ROOT, check=True)

    compile_target(r"app\弈局助手.exe", r"src\App.cs", "winexe")
    print("Built app/弈局助手.exe", flush=True)
    if args.test:
        (ROOT / ".cache").mkdir(exist_ok=True)
        for name in ("Tests", "Series"):
            exe = ROOT / ".cache" / (name + ".exe")
            compile_target(exe, str(ROOT / "tests" / (name + ".cs")), "exe")
            subprocess.run([str(exe)], cwd=ROOT, check=True)


if __name__ == "__main__":
    build()
