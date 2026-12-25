# dev-project

An empty Unity project for compiling and testing `com.simam.otel`. It uses only packages that ship with the editor, so
opening it downloads nothing. Everything here is made up.

- `Assets/Tests`: scene spans. They need scenes in the build settings, so they can't live in the package.
- `Assets/Tests/TracedRequestsSampleTests.cs`: runs the package's sample. Import it first with the first command below. The
  copy in `Assets/Samples` isn't committed.
- `Assets/AddressablesTests`: skipped unless Addressables is in the project. Last run on 24 Dec 2026 with 2.9.1, in a
  scratch copy.
- `Assets/Smoke`: sends one trace and a set of metrics from a real build. It reads `smoke.json` from beside `index.html`
  (or the `.exe`), so no key is ever inside a build. Fields: `endpoint`, `key`, `api`, `json`, `gzip`, and `quit`, which sends
  one span and quits at once.

Run from this folder, with the path to your Unity 6 editor in `$unity`. Close the project in the editor first.

```powershell
& $unity -batchmode -quit -projectPath . -executeMethod DevProject.ImportSample -logFile import.log
& $unity -batchmode -projectPath . -runTests -testPlatform PlayMode -testResults play.xml -logFile play.log
& $unity -batchmode -projectPath . -runTests -testPlatform EditMode -testResults edit.xml -logFile edit.log
& $unity -batchmode -quit -projectPath . -buildTarget WebGL -executeMethod DevProject.BuildWeb -logFile web.log
& $unity -batchmode -quit -projectPath . -buildTarget Win64 -executeMethod DevProject.BuildWindows -logFile win.log
```

`BuildWeb` makes an IL2CPP web build in `Builds/Web`, with code stripping on High. `BuildWindows` makes a Mono build in
`Builds/Windows`. Copy that one to a plain folder before running it: from this repository's folder it stopped at once,
unable to find `mscorlib.dll`.

Built by Junaid Malik · Simam Digital
