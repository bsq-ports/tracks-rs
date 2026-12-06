# TracksRs .NET bindings

Managed bindings for the [`tracks-rs`](../../README.md) animation engine, targeting **.NET Standard 2.0** (Unity 2019.4+) and **.NET 10**.

The package bundles the native library for the platforms listed below and wraps every Rust entry point in a panic firewall, so a Rust `panic!` becomes a `TracksException` instead of aborting the host process.

## Installation

### NuGet

```xml
<PackageReference Include="dev.totalbs.tracks_rs" Version="0.2.0" />
```

The native libraries are picked up automatically from `runtimes/<rid>/native/` on Windows, Linux and Android.

### Unity

Use the UPM package in [`../unity`](../unity/README.md) instead. It contains the same assembly plus Unity plugin folders and `.meta` files.

## Bundled platforms

| RID | Native file | Status |
| --- | --- | --- |
| `linux-x64` | `libtracks_rs.so` | bundled |
| `win-x64` | `tracks_rs.dll` (GNU toolchain, no MSVC runtime needed) | bundled |
| `android-arm64` | `libtracks_rs.so` | bundled |
| `android-arm` | `libtracks_rs.so` | bundled |
| `android-x64` | `libtracks_rs.so` | bundled |
| `osx-x64` / `osx-arm64` | `libtracks_rs.dylib` | build on macOS |
| `ios-arm64` | `libtracks_rs.a` | build on macOS |

To add a platform, run `build-native.sh` on a host that can target it, then `dotnet pack`. See [Building from source](#building-from-source).

## Quick start

```csharp
using System;
using TracksRs;

using var context = new BaseProviderContext();
context.SetFloat("baseSongTime", 0.5f);

using var points = FloatPointDefinition.Parse(
    "[[0.0, 0.0], [1.0, 1.0]]", context);

for (var time = 0f; time <= 1f; time += 0.25f)
{
    var value = points.Interpolate(time, context).AsFloat();
    Console.WriteLine($"{time}: {value}");
}
```

### Tracks and a holder

```csharp
using var holder = new TracksHolder();

var track = new Track("player");
var key = holder.AddTrack(track); // ownership moves into the holder

Track borrowed = holder.GetTrack(key); // do not dispose borrowed tracks
borrowed.Name = "renamed";

// Callbacks can be registered per track. Keep the returned registration
// alive for as long as the callback should fire.
using var registration = borrowed.RegisterGameObjectCallback(
    (pointer, added) => Console.WriteLine($"{pointer} added={added}"));

borrowed.RegisterGameObject(new IntPtr(0x1234));
```

### Events and timelines

```csharp
using var definition = BasePointDefinition.Parse(
    "[[0.0, 0.0], [1.0, 1.0]]", TracksValueType.Float, context);

using var eventData = EventData.Create(
    1f, Easing.EaseLinear, 0, 0f,
    EventTarget.ByProperty(TracksEventKind.AnimateTrack, PropertyNames.Time),
    definition, key);

using var timeline = new TimelineCoroutineManager();
timeline.AddEvent(120f, eventData);
timeline.Apply(0.5f, context, holder);
```

Events can also be parsed straight from beatmap JSON. One `EventData` is returned per (track, property) pair, and the caller disposes each:

```csharp
EventData[] events = EventData.FromJson(
    "{\"b\": 4, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"timeline\", \"duration\": 2, \"time\": \"Ramp\"}}",
    120f, holder, context,
    namedPointDefinitions: "{\"Ramp\": [[0, 0], [1, 1]]}");
foreach (var e in events) { timeline.AddEvent(120f, e); e.Dispose(); }
```

Path-property objects (such as an object's `animation` field) parse into a `PathPropertiesMap`:

```csharp
using var animation = PathPropertiesMap.Parse(
    "{\"offsetPosition\": [[0, 10, 0, 0], [0, 0, 0, 1]]}", context);
TracksValue? offset = animation.GetPathProperty(PropertyNames.OffsetPosition)?.Interpolate(0.5f, context);
```

See the XML documentation on the public types for the full surface, and [`src/TracksRs`](src/TracksRs) for the source.

## Panic safety

Rust aborts the process if a panic escapes an `extern "C"` function. Every exported function therefore catches panics internally and records the message in a thread-local error slot. The managed wrappers check that slot after each call and throw:

```csharp
try
{
    holder.AddTrack(new Track("duplicate"));
}
catch (TracksException exception)
{
    Console.WriteLine($"native error: {exception.Message}");
}
```

The native context remains usable after a caught panic: the next calls behave normally, and the error does not leak into them.

- Set `TracksRuntime.ThrowOnError = false` to check errors manually with `TracksRuntime.TryTakeError(out var message)`.
- `TracksRuntime.ClearError()` discards a stale error.
- Segfaults and use-after-free are **not** catchable. Never use a wrapper after `Dispose()`, and do not pass borrowed track handles back to ownership-taking APIs.

## Threading

`BaseProviderContext`, `Track`, `TracksHolder`, `CoroutineManager` and `TimelineCoroutineManager` are **not thread-safe**. They mirror the Rust structures, which are designed for a single animation thread. Use them from one thread, or guard access with your own lock. The panic error slot is thread-local, so a panic on a worker thread is only visible on that thread.

## Lifetime rules

- Wrappers implement `IDisposable` and own their native handle unless created as a borrowed view. Always prefer `using`.
- `TracksHolder.AddTrack` consumes the `Track`; the managed object is disposed and must not be used afterwards, even if the call throws.
- Tracks returned by `GetTrack`, `GetTrackByName` and `GetTracks`, and values returned by `Track.GetValues()`, are borrowed. Do not dispose them.
- Call `TracksRuntime.Shutdown()` before the process unloads the native library (for example Unity `OnApplicationQuit`) so finalizers do not call into unloaded code.

## Building from source

Requirements: Rust (see `rust-toolchain.toml`), the .NET SDK, and a C linker for each target.

```bash
# Native libraries + managed assembly + Unity package, for every target this
# host can build.
./build-native.sh

# Explicit targets: managed linux-x64 win-x64 android macos ios
./build-native.sh managed linux-x64

# Unit/smoke tests (uses the bundled linux-x64 library)
dotnet run --project tests/TracksRs.SmokeTests -c Release

# NuGet package (output in src/TracksRs/bin/Release)
dotnet pack src/TracksRs/TracksRs.csproj -c Release
```

Cross-compilation notes:

- Windows: `rustup target add x86_64-pc-windows-gnu` and install `mingw-w64`.
- Android: install `cargo-ndk` and an NDK, then set `ANDROID_NDK_HOME`.
- macOS/iOS: must be built on macOS.
- `aarch64-unknown-linux-gnu` additionally needs `aarch64-linux-gnu-gcc`.

The Rust side of the ABI is documented in [`../../shared/bindings.h`](../../shared/bindings.h) and [`../../src/ffi`](../../src/ffi).

## License

GPL-3.0-or-later. See [`../../LICENSE`](../../LICENSE).
