"""Build the x64 portable executable with the Windows .NET Framework compiler."""
from pathlib import Path
import json
import os
import re
import subprocess
import tempfile

from PIL import Image

root = Path(__file__).resolve().parent.parent
os.chdir(root)
src = Path("native/Sources")
core = (src / "ChordCore.swift").read_text(encoding="utf8")
tests = (src / "CoreSelfTest.swift").read_text(encoding="utf8")
model = (src / "AppModel.swift").read_text(encoding="utf8")


def templates(kind):
    for row in re.findall(kind + r"Template\((.*)\)", core):
        fields = dict(re.findall(r'(\w+): (\[[^\]]*\]|"[^"]*"|[\d.]+|true)', row))
        fields["omit"] = re.sub(r'(\d+):', r'"\1":', fields.get("omit", "[]"))
        fields["omit"] = "{" + fields["omit"][1:-1] + "}"
        yield {k: json.loads(v) for k, v in fields.items()}


def array(items, t="int"):
    return "new " + t + "[]{" + ", ".join(json.dumps(x, ensure_ascii=False) for x in items) + "}"


def tables():
    yield "static class Data {"
    yield "public static readonly Chord[] Chords = {"
    for row in templates("Chord"):
        costs = ",".join("{%s,%s}" % x for x in row["omit"].items())
        yield 'new Chord("%s", %s, %s, %s, %s, new System.Collections.Generic.Dictionary<int,double>{%s}),' % (
            row["display"], array(row["intervals"]), row["score"], array(row["essential"]),
            array(row.get("aliases", []), "string"), costs)
    yield "};\npublic static readonly Scale[] Scales = {"
    for row in templates("Scale"):
        yield 'new Scale("%s","%s","%s",%s),' % (
            row["id"], row["name"], row.get("family", ""), array(row["intervals"]))
    yield "};"
    pref = re.search(r"scaleAliasPref = (\[.*?\])", core, re.S)[1]
    yield "public static readonly string[] Preference = " + array(json.loads(pref), "string") + ";"
    demos = json.loads(re.search(r"demos: \[\[Int\]\] = (\[.*?\n    \])", model, re.S)[1])
    yield "public static readonly int[][] Demos = {" + ",".join(map(array, demos)) + "};"
    for name in ("required", "splits"):
        block = tests.split("let " + name + ":")[1].split(" = [")[1].split("\n    ]")[0]
        yield "public static readonly string[][] " + name + " = {"
        for row in re.findall(r'\(("[^"]*"(?:, (?:"[^"]*"|nil))+)\)', block):
            yield "new string[]{" + row.replace("nil", "null") + "},"
        yield "};"
    yield "}"


framework = Path(os.environ["WINDIR"]) / "Microsoft.NET/Framework64/v4.0.30319"
output = Path("release/Windows-x64/Chord Namer.exe")
output.parent.mkdir(parents=True, exist_ok=True)
with tempfile.TemporaryDirectory(dir=output.parent) as tmp:
    path = Path(tmp)
    generated = path / "Tables.cs"
    generated.write_text("\n".join(tables()), encoding="utf-8-sig")
    icon = path / "app.ico"
    # Package the existing synth artwork in Windows' multi-resolution icon format.
    with Image.open("desktop/build/icon-1024.png") as image:
        image.save(icon, sizes=[(s, s) for s in (16, 20, 24, 32, 40, 48, 64, 128, 256)])
    exe = path / output.name
    subprocess.run([framework / "csc.exe", "/nologo", "/target:winexe", "/platform:x64",
                    "/optimize+", "/codepage:65001", "/warnaserror+", "/win32icon:" + str(icon),
                    "/win32manifest:windows/app.manifest", "/out:" + str(exe),
                    "/lib:" + str(framework / "WPF"),
                    "/r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll",
                    "/resource:desktop/build/icon-1024.png,synth.png",
                    "/resource:windows/symbols.txt,symbols.txt",
                    "/resource:windows/View.xaml,View.xaml",
                    "/resource:vendor/licenses/Bravura.txt,Bravura.txt",
                    generated, *sorted(Path("windows").glob("*.cs"))], check=True)
    exe.replace(output)
print(output.resolve())
