# MAUI Windows CollectionView2: non-layout item root that gains a WrapperView crashes

On Windows, .NET MAUI 11's default `CollectionViewHandler2` hosts a non-layout item-template root (`Label`, `Image`, `Shape`, `ActivityIndicator`) directly as the `Content` of a WinUI `ContentControl`. When that view later needs a `WrapperView` (Background, Clip, Shadow, Image `AspectFill`), `SetupContainer` throws `COMException 0x800F1000` ("Element is already the child of another element"), and removing the wrapper leaves the item blank.

## Reproduce locally (Windows x64, .NET SDK 11.0.100)

```powershell
dotnet publish MauiCv2Repro.csproj -c Release -p:UseWindowsCollectionView2Handler=true -o out/app
./eng/run-scenarios.ps1 -AppDirectory out/app -ResultsDirectory results/cv2 -Scenarios 's1-label-background-after-load'
```

Expected: `REPRO-RESULT scenario=s1-label-background-after-load handler=CollectionViewHandler2 outcome=clean`.
Observed: `outcome=com-exception-0x800F1000`.

## Versions

- Microsoft.Maui.Controls 11.0.10, `net11.0-windows10.0.19041.0`, unpackaged, self-contained, CoreCLR
- .NET SDK 11.0.100 (`global.json`), runner `windows-2025`

## Legs

`.github/workflows/repro.yml` runs each leg in Debug and Release. The app tests itself, one scenario per process, and writes `results/<leg>-<config>/<scenario>.json`. `eng/assert-results.ps1` compares each result with `eng/expected.json` and fails on a mismatch, a missing result file or the wrong handler (no vacuous pass). The workflow is green only when every leg matches.

| Leg | Handler | Scenarios | Expected |
| --- | --- | --- | --- |
| `cv2` (bug) | `CollectionViewHandler2` (default) | s1 Label Background after load, s3 Selected-state Background, s4 Shadow after load, s6 Header Label Background after load | `COMException 0x800F1000` |
| | | s2 Label Background set in template, then cleared | item left blank |
| | | s5 Image `AspectFill` in template | `0x800F1000` (or process crash) |
| | | c1 Grid-wrapped Label (workaround) | clean |
| `cv1` (control) | `CollectionViewHandler` (`UseWindowsCollectionView2Handler=false`) | s1-s5, c1 | clean |

No user-code fix exists for the handler itself: `SetupContainer` is internal to MAUI. The workaround (c1) is wrapping the item root in a `Grid` or `ContentView`; the other is `UseWindowsCollectionView2Handler=false`.

CI: (run link added after the first run)
Upstream issue: (to be filed)

## Root cause and recommended fix

`ViewHandler<TVirtualView,TPlatformView>.SetupContainer` (`src/Core/src/Handlers/View/ViewHandlerOfT.Windows.cs`) detaches the view only from a `Panel` parent, then sets `WrapperView.Child`. `ElementWrapper` in `Items2/Windows/ItemFactory.cs` is a `ContentControl`, so the view keeps its parent and `WrapperView.CachedChildren.Add` throws. `RemoveContainer` likewise re-inserts only into a `Panel`. `CollectionViewHandler` (CV1) wrapped non-layout roots in a `Panel`, so this is specific to CV2.

Fix: have `SetupContainer` and `RemoveContainer` treat a `ContentControl` parent like a `Panel` (set `Content = null`, swap, then set `Content = ContainerView ?? PlatformView`), or host non-layout roots in a `Panel` in `ElementWrapper` and `MauiItemsView` (header, footer, empty view).

## License

MIT, see `LICENSE`.
