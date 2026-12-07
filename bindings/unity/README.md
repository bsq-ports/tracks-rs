# Tracks RS for Unity

Managed Unity bindings for [`tracks-rs`](https://github.com/bsq-ports/tracks-rs), an engine-independent port of Heck's base providers, tracks and point definitions.

The package ships a .NET Standard 2.0 assembly plus prebuilt native plugins, so no Rust toolchain is required in a Unity project.

## Installation

### Local package

1. Copy or clone this repository.
2. In Unity open **Window > Package Manager**.
3. Click **+ > Add package from disk...** and select `bindings/unity/package.json`.
4. For a Git dependency, add this to `Packages/manifest.json`:

   ```json
   "dev.totalbs.tracks-rs": "https://github.com/bsq-ports/tracks-rs.git?path=bindings/unity"
   ```

### Bundled platforms

| Platform | Architecture | Status |
| --- | --- | --- |
| Windows Standalone / Editor | x86_64 | bundled |
| Linux Standalone / Editor | x86_64 | bundled |
| Android | arm64-v8a, armeabi-v7a, x86_64 | bundled |
| macOS / iOS | arm64, x86_64 | build on a macOS host with `bindings/dotnet/build-native.sh macos ios` |

For iOS, link `libtracks_rs.a` manually and define `TRACKS_RS_STATIC` in the player settings. This switches the P/Invoke target from `tracks_rs` to `__Internal`.

## Quick start

```csharp
using TracksRs;
using TracksRs.Unity;
using UnityEngine;

public sealed class TracksDemo : MonoBehaviour
{
    private BaseProviderContext _context;
    private TracksHolder _holder;
    private TrackKey _trackKey;

    private void Awake()
    {
        _context = new BaseProviderContext();
        _holder = new TracksHolder();

        using (var track = new Track("player"))
        {
            _trackKey = _holder.AddTrack(track); // ownership moves to the holder
        }
    }

    private void Update()
    {
        _context.SetFloat("baseSongTime", Time.time);

        var track = _holder.GetTrack(_trackKey);
        var values = track.GetValues();
        if (values.LocalPosition is { } position)
        {
            transform.localPosition = position.ToUnity();
        }
    }

    private void OnDestroy()
    {
        TracksRuntime.Shutdown(); // stop finalizers before plugin unload
        _context.Dispose();
        _holder.Dispose();
    }
}
```

## Point definitions

```csharp
using var context = new BaseProviderContext();
using var points = Vector3PointDefinition.Parse(
    "[[0.0, 0.0, 0.0, 0.0], [1.0, 2.0, 3.0, 1.0]]", context);

context.SetFloat("baseSongTime", 0.5f);
System.Numerics.Vector3 value = points.Interpolate(0.5f, context).AsVector3();
```

## Math types

The library uses `System.Numerics.Vector3`, `Vector4` and `Quaternion`, so it has no Unity dependency. The package's `TracksRs.Unity` assembly converts to and from Unity's types:

```csharp
using TracksRs.Unity;

transform.localPosition = values.LocalPosition.Value.ToUnity();   // System.Numerics -> UnityEngine
context.SetVector3("baseHeadPosition", head.position.ToNumerics()); // UnityEngine -> System.Numerics
material.color = values.Color.Value.ToUnityColor();
```

In files that also import `UnityEngine`, `Vector3` means Unity's type; write the library's as `System.Numerics.Vector3`, or let `var` and patterns such as `is { } position` infer it.

JSON is passed to the native library as text and parsed there; invalid JSON throws `TracksException`. Beatmap events and path-property maps can be parsed the same way with `EventData.FromJson` and `PathPropertiesMap.Parse`.

## Panic safety

Every native entry point is wrapped in a panic firewall, so a Rust `panic!` never unwinds across the C ABI (which would abort the process on modern Rust). Instead the message is stored per thread and the managed wrapper throws `TracksException`:

```csharp
try
{
    holder.AddTrack(new Track("duplicate"));
}
catch (TracksException exception)
{
    Debug.LogWarning($"Native error: {exception.Message}");
}
```

`TracksRuntime.ThrowOnError = false` switches to a mode where you call `TracksRuntime.TryTakeError(out var message)` yourself. Panics never corrupt the native state, but a panic during a partially completed operation can still leave that single operation half-applied.

The firewall cannot catch segfaults or other memory-safety bugs caused by invalid native handles. Do not use wrappers after `Dispose()`.

## Threading and lifetime

- `BaseProviderContext`, `Track`, `TracksHolder` and the timeline managers are **not thread-safe**. Use them from one thread (normally the Unity main thread) or synchronize externally.
- Wrappers own their native handle and free it on `Dispose()`. A finalizer frees it if you forget, but prefer explicit `using`.
- `TracksHolder.AddTrack` transfers ownership of the `Track`; the managed instance is disposed afterwards and must not be used again.
- Tracks returned by `TracksHolder.GetTrack`, `GetTrackByName` and `GetTracks` are borrowed. Do not dispose them.
- Call `TracksRuntime.Shutdown()` in `OnDestroy`/`OnApplicationQuit` so finalizers do not call into a native plugin that Unity is unloading.

## Native library loading

On desktop the default `DllImport("tracks_rs")` probing finds the bundled plugin. To load a specific file (for example a patched build), call this before using any other API:

```csharp
#if NET5_0_OR_GREATER
TracksRuntime.UseNativeLibrary("/absolute/path/to/libtracks_rs.so");
#endif
```

This API is .NET-only; Unity's Mono/IL2CPP runtime uses the plugin importer.

## License

GPL-3.0-or-later. See the repository `LICENSE` file.
