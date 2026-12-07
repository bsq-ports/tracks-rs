# Bindings

This directory contains language bindings built on top of the `tracks-rs` C ABI in [`../src/ffi`](../src/ffi) (declared in [`../shared/bindings.h`](../shared/bindings.h)).

| Binding | Directory | Targets |
| --- | --- | --- |
| .NET / Unity | [`dotnet`](dotnet) | .NET Standard 2.0, .NET 10 |
| Unity package | [`unity`](unity) | Unity 2019.4+, Windows/Linux/Android prebuilt |

## Getting started

Add the [NuGet package](dotnet/README.md#installation) (or the [Unity package](unity/README.md#installation)), then:

```csharp
using System;
using TracksRs;

using var context = new BaseProviderContext();
using var holder = new TracksHolder();
holder.AddTrack(new Track("cube")); // a track must exist before an event can target it

using var timeline = new TimelineCoroutineManager();
var events = EventData.FromJson(
    "{\"b\": 0, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"cube\", \"duration\": 4, " +
    "\"offsetPosition\": [[0, 0, 0, 0], [0, 10, 0, 1]]}}",
    bpm: 120f, holder, context);
foreach (var e in events)
{
    timeline.AddEvent(120f, e); // the timeline keeps a copy
    e.Dispose();
}

timeline.Apply(1f, context, holder); // song time in seconds: 1 s is beat 2 of 4
var offset = holder.GetTrackByName("cube").GetValues().OffsetPosition;
Console.WriteLine(offset); // (0, 5, 0)
```

The flow is always the same: create the tracks, turn beatmap events into `EventData`, add them to a timeline, then `Apply` a song time and read each track's values.

## Examples

### Loading a beatmap

Both examples below use this class. It reads a V3 beatmap's `customData`, creates every track its events name, and adds the events to a seekable timeline. It uses `System.Text.Json`; in Unity, use any JSON library instead. The native side only needs the raw text of each event and of `pointDefinitions`.

```csharp
using System;
using System.Collections.Generic;
using System.Text.Json;
using TracksRs;

// Loads a V3 beatmap's Heck events and plays them back at any song time.
public sealed class MapAnimator : IDisposable
{
    public BaseProviderContext Context { get; } = new BaseProviderContext();
    public TracksHolder Tracks { get; } = new TracksHolder();
    private readonly TimelineCoroutineManager _timeline = new TimelineCoroutineManager();
    private readonly float _bpm;
    private readonly string? _pointDefinitions;

    public MapAnimator(string beatmapJson, float bpm)
    {
        _bpm = bpm;
        using var map = JsonDocument.Parse(beatmapJson);
        if (!map.RootElement.TryGetProperty("customData", out var customData))
        {
            return;
        }

        if (customData.TryGetProperty("pointDefinitions", out var definitions))
        {
            _pointDefinitions = definitions.GetRawText();
        }

        if (!customData.TryGetProperty("customEvents", out var events))
        {
            return;
        }

        // Every track an event names must exist before the event is parsed.
        foreach (var customEvent in events.EnumerateArray())
        {
            if (customEvent.GetProperty("d").TryGetProperty("track", out var track))
            {
                AddTracks(track);
            }
        }

        foreach (var customEvent in events.EnumerateArray())
        {
            AddEvent(customEvent.GetRawText());
        }
    }

    // Adds one event object (`{"b": .., "t": .., "d": {..}}`) and returns its ids,
    // one per (track, property) pair, so it can be removed again with RemoveEvent.
    public List<EventId> AddEvent(string eventJson)
    {
        var ids = new List<EventId>();
        foreach (var eventData in EventData.FromJson(eventJson, _bpm, Tracks, Context, _pointDefinitions))
        {
            using (eventData) // the timeline keeps a copy
            {
                ids.Add(_timeline.AddEvent(_bpm, eventData));
            }
        }
        return ids;
    }

    public void RemoveEvent(IEnumerable<EventId> ids)
    {
        foreach (var id in ids)
        {
            _timeline.RemoveEvent(id);
        }
    }

    // Writes every animated property's value at `songTime` (seconds) into the tracks.
    // Works forwards and backwards, so it can follow a scrubbing playhead.
    public void Seek(float songTime)
    {
        Context.SetFloat("baseSongTime", songTime);
        _timeline.Apply(songTime, Context, Tracks);
    }

    public Track? GetTrack(string name) => Tracks.TryGetTrackByName(name);

    private void AddTracks(JsonElement track)
    {
        if (track.ValueKind == JsonValueKind.Array)
        {
            foreach (var name in track.EnumerateArray())
            {
                AddTracks(name);
            }
        }
        else if (Tracks.TryGetTrackByName(track.GetString()!) == null)
        {
            Tracks.AddTrack(new Track(track.GetString()!));
        }
    }

    public void Dispose()
    {
        _timeline.Dispose();
        Tracks.Dispose();
        Context.Dispose();
    }
}
```

### Map editor preview

A timeline can be applied at any song time, in any order, so an editor can follow its playhead directly, including when scrubbing backwards. Keep the ids that `AddEvent` returns so that edits and undo touch only one event.

```csharp
using var animator = new MapAnimator(File.ReadAllText("ExpertPlusStandard.dat"), bpm: 120f);

// Playhead moved (playing, scrubbing or jumping back).
animator.Seek(playheadSeconds);
TrackValues left = animator.GetTrack("left")!.GetValues();
DrawGizmo(left.OffsetPosition, left.Dissolve);

// The user adds an event; remember its ids for undo.
List<EventId> ids = animator.AddEvent(
    "{\"b\": 2, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"right\", \"duration\": 1, " +
    "\"offsetPosition\": [[0, 0, 0, 0], [3, 0, 0, 1]]}}");
animator.Seek(playheadSeconds);

// Undo: the track falls back to whatever the remaining events say.
animator.RemoveEvent(ids);
animator.Seek(playheadSeconds);
```

Invalid JSON or an event that names an unknown track throws `TracksException`, so show the message next to the event the user is editing.

### Mod (Unity)

In a mod, the song clock drives the same timeline every frame, and each track's values are written to the objects on that track. Per-frame work uses the batch APIs, so a frame costs a handful of native calls however many tracks and objects there are, and allocates nothing.

Objects are registered on their track with `Track.RegisterGameObject`, so the track is the only list of its objects. The library keeps each registered object alive until it is unregistered or its track is destroyed or reset; there are no handles to manage.

```csharp
using System.Collections.Generic;
using TracksRs;
using UnityEngine;

public sealed class MapAnimation : MonoBehaviour
{
    public AudioSource song;
    public Transform head;

    private MapAnimator _animator;
    private readonly List<Track> _animatedTracks = new List<Track>(); // tracks with at least one object
    private TrackValuesBatch _values;
    private BaseValueBatch _bases;
    private Transform[] _objects = new Transform[64]; // reused every frame

    public void Load(string beatmapJson, float bpm)
    {
        _animator = new MapAnimator(beatmapJson, bpm);
        _bases = new BaseValueBatch("baseHeadPosition", "baseHeadRotation");
    }

    // Call for each spawned object whose customData has a "track".
    public void Attach(Transform target, string trackName)
    {
        var track = _animator.GetTrack(trackName);
        if (track == null) return;

        track.RegisterGameObject(target);
        if (!_animatedTracks.Exists(t => t.Name == trackName))
        {
            _animatedTracks.Add(track);
            _values = null; // the set of tracks changed: rebuild the batch on the next frame
        }
    }

    // Call when the object despawns.
    public void Detach(Transform target, string trackName) =>
        _animator.GetTrack(trackName)?.UnregisterGameObject(target);

    private void Update()
    {
        // Several base values change every frame, so set them in one call (see BaseValueBatch).
        var p = head.position;
        var r = head.rotation;
        _bases[0] = new TracksVector3(p.x, p.y, p.z);
        _bases[1] = new TracksQuaternion(r.x, r.y, r.z, r.w);
        _animator.Context.SetValues(_bases);

        _animator.Seek(song.time);

        // Every track's values in one call.
        _values ??= new TrackValuesBatch(_animatedTracks);
        _values.Update();
        for (var i = 0; i < _values.Count; i++)
        {
            ref readonly var values = ref _values[i];
            var count = _values.GetTrack(i).GetGameObjects(ref _objects);
            for (var j = 0; j < count; j++)
            {
                var target = _objects[j];
                if (values.OffsetPosition is TracksVector3 v)
                {
                    target.localPosition = new Vector3(v.X, v.Y, v.Z);
                }
                if (values.LocalRotation is TracksQuaternion q)
                {
                    target.localRotation = new Quaternion(q.X, q.Y, q.Z, q.W);
                }
            }
        }
    }

    private void OnDestroy()
    {
        _bases?.Dispose();
        _animator?.Dispose(); // also releases every object still attached
    }

    // Only on quit: after this, wrappers that were never disposed are leaked, not freed.
    private void OnApplicationQuit() => TracksRuntime.Shutdown();
}
```

Notes and walls move along a path over their lifetime. Sample it with each object's progress `t` (0 at spawn, 1 at despawn). `AssignPathAnimation` events set a track's path, and an object's own `animation` object parses into a `PathPropertiesMap`. Both have batch forms that sample every visible object in one call, writing straight into arrays you reuse every frame:

```csharp
// Once per object, from its customData.animation.
var animation = PathPropertiesMap.Parse(animationJson, _animator.Context);

// Reused every frame; sized for the most objects you expect to be visible.
var times = new float[256];
var trackPaths = new TrackPathValues[256];
var ownPaths = new TrackPathValues[256];
var ownMaps = new PathPropertiesMap[256];

// Every frame, for the `count` visible objects on `track`:
// fill times[i] with each object's progress and ownMaps[i] with its own animation (or null).
track.GetPathValues(times, trackPaths, count, _animator.Context);
PathPropertiesMap.GetValues(ownMaps, times, ownPaths, count, _animator.Context);
float? dissolve = ownPaths[0].Dissolve ?? trackPaths[0].Dissolve;
```

Use `TimelineCoroutineManager` whenever the song time can jump, for example in practice mode or after a seek. `CoroutineManager` runs events forwards only.

## Panic safety

Rust aborts the process when a panic unwinds out of an `extern "C"` function. Every exported function is wrapped by a panic firewall ([`../src/ffi/guard.rs`](../src/ffi/guard.rs)) that catches the panic, stores the message in a thread-local slot, and returns a default value. Bindings read that slot and raise a normal host exception instead of crashing.

See [`dotnet/README.md`](dotnet/README.md#panic-safety) for the managed API and [`../tests/ffi_panic_safety.rs`](../tests/ffi_panic_safety.rs) for the Rust regression tests.

## Regenerating the C header

```bash
cargo build --features json,ffi
```

`shared/bindings.h` is written by `build.rs` via cbindgen. Keep it in sync whenever the FFI surface changes, then rebuild the bindings.

## Building the .NET and Unity artifacts

```bash
cd dotnet
./build-native.sh                     # all targets this host supports
./build-native.sh managed linux-x64   # or pick targets
dotnet run --project tests/TracksRs.SmokeTests -c Release
dotnet pack src/TracksRs/TracksRs.csproj -c Release
```

`build-native.sh` copies each native library into both `dotnet/src/TracksRs/runtimes/<rid>/native/` (NuGet) and `unity/Runtime/Plugins/` (UPM), rebuilds the managed assembly, and refreshes the Unity `.meta` files with [`scripts/generate-unity-metas.py`](scripts/generate-unity-metas.py).

Cross-compilation requirements are listed in [`dotnet/README.md`](dotnet/README.md#building-from-source). macOS/iOS artifacts can only be produced on a macOS host.

## Native layouts

The managed struct definitions in [`dotnet/src/TracksRs/Interop/NativeTypes.cs`](dotnet/src/TracksRs/Interop/NativeTypes.cs) mirror the `#[repr(C)]` types in `src/ffi/types.rs` exactly. If you change a native struct, update both sides and bump the managed package version.
