#!/bin/bash
# Builds out/app and the installer in out/release. Needs the C# compiler that ships with Windows and Inno Setup 6.
# "build.sh test" also builds out/test: the same installer, but for the current user, used by dev/setup-test.ps1.
set -e; cd "$(dirname "$0")"
VERSION=1.11
CSC=/c/Windows/Microsoft.NET/Framework64/v4.0.30319/csc.exe
mkdir -p out/app/server out/app/licenses out/app/voices out/release
cp vendor/node/node.exe out/app/; cp -r devdata/engine out/app/
[ -d devdata/voices ] && cp devdata/voices/*.zvoice out/app/voices/
cp -r src/server/. out/app/server/
mkdir -p out/obj; echo "[assembly: System.Reflection.AssemblyVersion(\"$VERSION.0.0\")]" > out/obj/Version.cs
$CSC -nologo -target:library -platform:anycpu -optimize+ -warn:4 -codepage:65001 '-out:out\app\GoogleSapiEngine.dll' 'src\sapi\*.cs' 'out\obj\Version.cs'
manager() { $CSC -nologo -target:winexe -platform:x64 -optimize+ -warn:4 -codepage:65001 '-win32manifest:src\manager\app.manifest' "-out:$1" $2 \
  -r:System.Web.Extensions.dll -r:System.Windows.Forms.dll -r:System.Drawing.dll -r:System.IO.Compression.dll -r:Microsoft.CSharp.dll -r:System.Core.dll \
  '-resource:src\manager\languages.tsv,languages.tsv' 'src\manager\*.cs' 'out\obj\Version.cs'; }
manager 'out\app\GoogleSapi.exe'
cp vendor/node/LICENSE out/app/licenses/node.txt; cp src/server/eld/LICENSE out/app/licenses/eld.txt
cp devdata/engine/LICENSE out/app/licenses/engine.txt; cp devdata/engine/EIGEN_LICENSE out/app/licenses/eigen.txt
rm -f out/app/README*.txt; for l in en ru he; do printf '\xEF\xBB\xBF' > out/app/README.$l.txt; cat docs/README.$l.txt >> out/app/README.$l.txt; done
ISCC=$(ls "$LOCALAPPDATA/Programs/Inno Setup 6/ISCC.exe" "/c/Program Files (x86)/Inno Setup 6/ISCC.exe" "/c/Program Files/Inno Setup 6/ISCC.exe" 2>/dev/null | head -1)
[ -n "$ISCC" ] || { echo "Inno Setup 6 is not installed" >&2; exit 1; }
"$ISCC" -Q "-DVersion=$VERSION" 'src\setup\setup.iss' & jobs=$!
if [ "$1" = test ]; then
  mkdir -p out/test/app; cp -r out/app/server out/app/engine out/app/licenses out/app/node.exe out/app/GoogleSapiEngine.dll out/app/README.*.txt out/test/app/
  manager 'out\test\app\GoogleSapi.exe' -define:TEST
  # Two versions, to test an update.
  for v in $VERSION 9.9; do "$ISCC" -Q -DTest "-DVersion=$v" 'src\setup\setup.iss'; done
fi
wait $jobs
# The updater of version 1.3 looks for an archive: the manager, which starts the installer beside it.
bridge() { rm -rf out/obj/bridge; mkdir -p out/obj/bridge/GoogleSapi; cp "$1" out/obj/bridge/GoogleSapi/GoogleSapi.exe; cp "$2" out/obj/bridge/GoogleSapi/GoogleSapi-Setup.exe
  rm -f "$3"; powershell.exe -NoProfile -c "Add-Type -A System.IO.Compression.FileSystem; [IO.Compression.ZipFile]::CreateFromDirectory('$PWD_W\\out\\obj\\bridge', '$PWD_W\\$(echo "$3" | tr / '\\')', 'NoCompression', \$false)"; }
PWD_W=$(cygpath -w "$PWD")
bridge out/app/GoogleSapi.exe out/release/GoogleSapi-Setup-$VERSION.exe out/release/GoogleSapi-$VERSION.zip
if [ "$1" = test ]; then bridge out/test/app/GoogleSapi.exe out/test/GoogleSapi-Setup-9.9.exe out/test/bridge.zip; fi
echo "built: $(du -sm out/app | cut -f1) MB"; ls -la out/release
