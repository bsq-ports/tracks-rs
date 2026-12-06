# Changelog

## Unreleased

- JSON is parsed natively from text. `TracksJsonValue` and the `Parse(TracksJsonValue, ...)` overloads are removed; use the `Parse(string, ...)` overloads.
- Added `EventData.FromJson` to parse V3 `AnimateTrack` / `AssignPathAnimation` events.
- Added `PathPropertiesMap` to parse path-property objects such as an object's `animation` field.

## 0.2.0

- First Unity package release.
- Bundled native plugins for Windows x86_64, Linux x86_64, Android arm64-v8a, armeabi-v7a and x86_64.
- Managed assembly built against .NET Standard 2.0.
- Rust panics are caught at the FFI boundary and surfaced as `TracksException` instead of terminating the Unity player.
