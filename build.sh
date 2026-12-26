#!/bin/bash
# Builds out/app and out/release. Needs only the C# compiler that ships with Windows, and Python for the archives.
set -e; cd "$(dirname "$0")"
VERSION=1.3
CSC=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe
mkdir -p out/app/server out/app/licenses out/app/voices out/release
cp vendor/node/node.exe out/app/; cp -r devdata/engine out/app/
[ -d devdata/voices ] && cp devdata/voices/*.zvoice out/app/voices/
cp src/server/*.js out/app/server/
mkdir -p out/obj; echo "[assembly: System.Reflection.AssemblyVersion(\"$VERSION.0.0\")]" > out/obj/Version.cs
$CSC -nologo -target:library -platform:anycpu -optimize+ -warn:4 -codepage:65001 '-out:out\app\GoogleSapiEngine.dll' 'src\sapi\*.cs' 'out\obj\Version.cs'
$CSC -nologo -target:winexe -platform:x64 -optimize+ -warn:4 -codepage:65001 '-win32manifest:src\manager\app.manifest' '-out:out\app\GoogleSapi.exe' \
  -r:System.Web.Extensions.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:Microsoft.CSharp.dll -r:System.Core.dll -r:System.IO.Compression.dll -r:System.IO.Compression.FileSystem.dll \
  '-resource:src\manager\languages.tsv,languages.tsv' 'src\manager\*.cs' 'out\obj\Version.cs'
cp vendor/node/LICENSE out/app/licenses/node.txt
cp devdata/engine/LICENSE out/app/licenses/engine.txt; cp devdata/engine/EIGEN_LICENSE out/app/licenses/eigen.txt
rm -f out/app/README*.txt; for l in en ru he; do printf '\xEF\xBB\xBF' > out/app/README.$l.txt; cat docs/README.$l.txt >> out/app/README.$l.txt; done
python - "$VERSION" <<'P'
import os, sys, zipfile
def pack(target, root, prefix='', skip=()):
    if os.path.exists(target): os.remove(target)
    with zipfile.ZipFile(target, 'w', zipfile.ZIP_DEFLATED) as z:
        for d, dirs, files in os.walk(root):
            dirs[:] = [x for x in dirs if x not in skip and x != '__pycache__']
            for f in files:
                p = os.path.join(d, f); z.write(p, prefix + os.path.relpath(p, root))
# Voices are left out: the program downloads them from Google.
pack(f'out/release/GoogleSapi-{sys.argv[1]}.zip', 'out/app', 'GoogleSapi/', ('voices',))
P
echo "built: $(du -sm out/app | cut -f1) MB"; ls -la out/release
