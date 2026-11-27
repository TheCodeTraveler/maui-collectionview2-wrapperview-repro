# MAUI Windows CollectionView2: non-layout item root that gains a WrapperView throws COMException 0x800F1000

On Windows, .NET MAUI 11's default `CollectionViewHandler2` hosts a non-layout item-template root (`Label`, `Image`; Shape and ActivityIndicator by source reading only) directly as the `Content` of a WinUI `ContentControl`. When that view later needs a `WrapperView` (Background, Clip, Shadow, Image `AspectFill`), `SetupContainer` throws `COMException 0x800F1000` ("No installed components were detected."), and removing the wrapper leaves the item blank.

## Reproduce locally (Windows x64)

Prerequisites: PowerShell 7 (`pwsh`), .NET SDK 11.0.100 (`global.json`) and the MAUI Windows workload:

```powershell
dotnet workload install maui-windows
```

One command per leg (publishes, runs every scenario in its own process, asserts):

```powershell
./eng/repro.ps1 -Leg cv2   # the bug
./eng/repro.ps1 -Leg cv1   # the control
./eng/repro.ps1 -Leg cv2-fix   # the fix, applied from user code
```

Expected on `cv2`: `BUG REPRODUCED ... threw 0x800F1000 from SetupContainer, s2 left the item blank, workaround c1 clean`.
Expected on `cv1`: `CONTROL CLEAN`.
Expected on `cv2-fix`: `FIX VERIFIED ... every scenario is clean`.

## Versions

- Microsoft.Maui.Controls 11.0.10, `net11.0-windows10.0.19041.0`, unpackaged, self-contained, CoreCLR
- .NET SDK 11.0.100 (`global.json`)
- Microsoft.WindowsAppSDK and the runner OS: the resolved values are written to `results/versions.txt` and the job summary of each CI run (runner `windows-2025`)

## Legs

`.github/workflows/repro.yml` runs each leg in Debug and Release. The app tests itself, one scenario per process, and writes `results/<leg>-<config>/<scenario>.json` with every exception's full `ToString()`. `eng/assert-results.ps1` compares each result with `eng/expected.json` and fails on a mismatch, a missing result file, the wrong handler, or a `0x800F1000` that was not thrown from `SetupContainer` at the trigger step. A scenario whose trigger did not take effect reports `trigger-not-applied` and fails, so nothing passes vacuously.

| Leg | Handler | Scenarios | Expected |
| --- | --- | --- | --- |
| `cv2` (bug) | `CollectionViewHandler2` (default) | s1 Label Background after load, s3 Selected-state Background, s4 Shadow after load, s5 Image `AspectFill` set after load, s6 Header Label Background after load, s7 Label Clip after load | `COMException 0x800F1000` |
| | | s2 Label Background set in template, then cleared | item left blank |
| | | c1 Grid-wrapped Label (workaround) | clean |
| | | c2 Image `AspectFill` set in the template | clean, with a WrapperView already in place (the wrapper is created before the view has a parent) |
| `cv2-fix` (fix) | `CollectionViewHandler2` with `ContentControlAware` Label and Image handlers (`REPRO_FIX=1`) | the same 9 scenarios as `cv2` | all clean |
| `cv1` (control) | `CollectionViewHandler` (`UseWindowsCollectionView2Handler=false`) | s1-s7, c1, c2 | clean |

Shape and ActivityIndicator are affected by the same code path (`NeedsContainer` plus `SetupContainer`), but no scenario exercises them; that part is from reading the source only.

Workarounds: wrap the item root in a `Grid` or `ContentView` (c1), or set `UseWindowsCollectionView2Handler=false`. The `cv2-fix` leg proves the recommended fix works from user code: `Platforms/Windows/ContentControlAwareHandlers.cs` subclasses `LabelHandler` and `ImageHandler` so `SetupContainer` and `RemoveContainer` re-parent through a `ContentControl` host. The real fix belongs in the base `ViewHandler<,>`.

CI: https://github.com/TheCodeTraveler/maui-collectionview2-wrapperview-repro/actions/runs/45930373654 (green = every leg matched its expected result)
Upstream issue: https://github.com/dotnet/maui/issues/40682

## Root cause and recommended fix

`ViewHandler<TVirtualView,TPlatformView>.SetupContainer` (`src/Core/src/Handlers/View/ViewHandlerOfT.Windows.cs`) detaches the view only from a `Panel` parent, then sets `WrapperView.Child`. `ElementWrapper` in `Items2/Windows/ItemFactory.cs` is a `ContentControl`, so the view keeps its parent and `WrapperView.CachedChildren.Add` throws. `RemoveContainer` likewise re-inserts only into a `Panel`. `CollectionViewHandler` (CV1) wrapped non-layout roots in a `Panel`, so this is specific to CV2.

Fix: have `SetupContainer` and `RemoveContainer` treat a `ContentControl` parent like a `Panel` (set `Content = null`, swap, then set `Content = ContainerView ?? PlatformView`), or host non-layout roots in a `Panel` in `ElementWrapper` and `MauiItemsView` (header, footer, empty view).

## License

MIT, see `LICENSE`.
