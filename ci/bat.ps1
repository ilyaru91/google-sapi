# publish.bat with a gh that only pretends.
$d = "$env:RUNNER_TEMP\fake"; New-Item $d -ItemType Directory | Out-Null
Add-Type -OutputType ConsoleApplication -OutputAssembly "$d\gh.exe" -TypeDefinition @'
using System; using System.IO; static class P { static int Main(string[] a) {
 string how = Environment.GetEnvironmentVariable("HOW"), f = Environment.GetEnvironmentVariable("COUNT"), s = string.Join(" ", a);
 if (s.StartsWith("workflow run")) { File.WriteAllText(f, "0"); return how == "signin" ? 1 : 0; }
 if (s.StartsWith("run list")) { bool more = s.Contains("status"); if (!more) { if (how != "first") Console.WriteLine("100"); return 0; }
  if (s != "run list -R ilyaru91/google-sapi -w publish.yml -L 1 --json databaseId,status,conclusion --jq .[0]|[.databaseId,.status+.conclusion]|@tsv") Console.Error.WriteLine("BAD ARGUMENTS " + s);
  int n = int.Parse(File.ReadAllText(f)) + 1; File.WriteAllText(f, n.ToString());
  if (n == 1) { if (how != "first") Console.WriteLine("100\tcompletedsuccess"); } else Console.WriteLine("101\t" + (n == 2 ? "in_progress" : how == "refuse" ? "completedfailure" : "completedsuccess")); return 0; }
 if (s.StartsWith("run view 101")) { Console.WriteLine("some line\npublish\tUNKNOWN STEP\t##[error]Version 1.15 is already published."); return 0; }
 if (s.StartsWith("release view")) { Console.WriteLine("https://github.com/x/releases/tag/v9"); return 0; } Console.WriteLine("? " + s); return 1; } }
'@
$env:COUNT = "$d\n.txt"; $old = $env:PATH; $env:PATH = "$d;$old"
foreach ($h in 'first', 'good', 'refuse', 'signin') { $env:HOW = $h; "=== $h"; '' | cmd /c ci\publish_try.bat }
$env:PATH = "$env:SystemRoot\System32"; '=== no gh'; '' | cmd /c ci\publish_try.bat
