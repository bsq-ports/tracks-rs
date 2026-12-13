# Changelog

## Unreleased

- The Unity package now ships the .NET Standard 2.1 build and needs Unity 2021.2 or later. The NuGet package adds a `netstandard2.1` target beside `netstandard2.0` and `net10.0`.
- Added `TracksHolder.GetValues(keys, results)` and `TracksHolder.GetPathValues(queries, results, context)`: one native call reads the values of many tracks by key, or samples path properties for many (track, time) pairs across tracks (`PathQuery`).
- Added `TimelineCoroutineManager.AddEvents`, which adds many events in one native call.
- Added `Span` overloads (netstandard2.1 and .NET 10) for every batch API: `Track.GetPathValues`, `PathPropertiesMap.GetValues`, the point definitions' `InterpolateBatch`, and the new holder and timeline batches. They write into caller buffers and allocate nothing.
- Added `Easings.TryParse`, which reads Heck easing names such as `easeInOutBack`.
- Math values use `System.Numerics.Vector3`, `Vector4` and `Quaternion`. `TracksVector3`, `TracksVector4` and `TracksQuaternion` are removed. The new `TracksRs.Unity` assembly adds `ToUnity()`, `ToUnityColor()` and `ToNumerics()` to convert to and from Unity's types.
- JSON is parsed natively from text. `TracksJsonValue` and the `Parse(TracksJsonValue, ...)` overloads are removed; use the `Parse(string, ...)` overloads.
- Added `EventData.FromJson` to parse V3 `AnimateTrack` / `AssignPathAnimation` events.
- Added `PathPropertiesMap` to parse path-property objects such as an object's `animation` field.
- Added batch APIs for per-frame work, each one native call with no allocation: `TrackValuesBatch`, `BaseValueBatch` with `BaseProviderContext.SetValues`, `Track.GetPathValues(times, results, count, context)` and `PathPropertiesMap.GetValues(maps, times, results, count, context)`.
- `TrackValues` and `TrackPathValues` are now read-only structs over the native layout, so reading them allocates nothing and batch calls write straight into arrays of them. Code that relied on them being classes (null checks, sharing one instance) needs updating.
- `TrackValues` and `TrackPathValues` properties return their own type instead of `TracksValue?`: `Vector3?` for positions and scale, `Quaternion?` for rotations, `Vector4?` for color and `float?` for the rest. Replace `values.Dissolve?.AsFloat()` with `values.Dissolve`.
- Fixed `TrackPathValues.DefinitePosition`, which was always null: it is a `Vector3?`, and the native `CPathPropertiesValues.definite_position` is now a `Vec3Option`.
- Added `PathPropertiesMap.GetValues(time, context)`.
- Added `Track.GetGameObjects(ref IntPtr[] buffer)`, which reuses the caller's buffer instead of allocating, and made `GetGameObjects()` copy without `Marshal.PtrToStructure`.
- Tracks accept managed game objects: `Track.RegisterGameObject(object)`, `UnregisterGameObject(object)`, `GetGameObjects<T>()`, `GetGameObjects<T>(ref T[] buffer)` and `RegisterGameObjectCallback<T>`. The library keeps registered objects alive until they are unregistered or the track is destroyed or reset.
- Game object callbacks no longer need their registration kept reachable: the library keeps them alive until disposed or until the track is destroyed or reset. Before, a callback whose registration and track wrapper were collected could crash when it fired.
- A successful call no longer makes a second native call to check for errors.

## 0.2.0

- First Unity package release.
- Bundled native plugins for Windows x86_64, Linux x86_64, Android arm64-v8a, armeabi-v7a and x86_64.
- Managed assembly built against .NET Standard 2.0.
- Rust panics are caught at the FFI boundary and surfaced as `TracksException` instead of terminating the Unity player.
