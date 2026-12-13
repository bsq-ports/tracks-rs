using System;
using System.Numerics;
using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace TracksRs.SmokeTests;

internal static class Program
{
    private static int _failures;

    private static void Main()
    {
        Run("runtime version", RuntimeVersion);
        Run("invalid point definition json", InvalidPointDefinitionJson);
        Run("event from json", EventFromJsonTest);
        Run("path properties map from json", PathPropertiesMapTest);
        Run("base provider context", BaseProviderContextTest);
        Run("float point definition", FloatPointDefinitionTest);
        Run("vector3 point definition", Vector3PointDefinitionTest);
        Run("quaternion point definition", QuaternionPointDefinitionTest);
        Run("float batch interpolation", FloatBatchTest);
        Run("path property", PathPropertyTest);
        Run("track name", TrackNameTest);
        Run("game object callback", GameObjectCallbackTest);
        Run("tracks holder", TracksHolderTest);
        Run("panic is caught (duplicate track)", PanicIsCaught);
        Run("timeline event lifecycle", TimelineEventTest);
        Run("base provider panic is caught", BaseProviderPanicTest);
        Run("track values batch", TrackValuesBatchTest);
        Run("path values batches", PathValuesBatchTest);
        Run("base value batch", BaseValueBatchTest);
        Run("error on another thread does not leak", OtherThreadErrorTest);
        Run("game objects into a reused buffer", GameObjectBufferTest);
        Run("managed game objects are kept alive by the library", ManagedGameObjectTest);
        Run("callbacks survive without caller references", CallbackRootingTest);
        Run("destroying tracks releases game objects", GameObjectReleaseTest);
        Run("game objects survive the holder moving its tracks", HolderGrowthTest);
        Run("holder batches by key", HolderBatchTest);
        Run("timeline adds events in bulk", TimelineAddEventsTest);
        Run("span batch overloads", SpanBatchTest);
        Run("easing names parse", EasingParseTest);
        Run("timeline batches at any times", TimelineBatchTest);
        Run("point definitions interpolate in one batch", PointDefinitionBatchTest);

        if (_failures == 0)
        {
            Console.WriteLine();
            Console.WriteLine("All smoke tests passed.");
            return;
        }

        Console.WriteLine();
        Console.WriteLine($"{_failures} smoke test(s) failed.");
        Environment.ExitCode = 1;
    }

    private static void HolderBatchTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        var up = holder.AddTrack(new Track("up"));
        var fade = holder.AddTrack(new Track("fade"));

        using var upPath = BasePointDefinition.Parse("[[0, 0, 0, 0], [0, 10, 0, 1]]", TracksValueType.Vector3, context);
        using var fadePath = BasePointDefinition.Parse("[[1, 0], [0, 1]]", TracksValueType.Float, context);
        using var dissolve = BasePointDefinition.Parse("[[0.5, 0]]", TracksValueType.Float, context);
        using var timeline = new TimelineCoroutineManager();
        using (var e = EventData.AssignPathAnimation(0f, Easing.EaseLinear, 0, 0f, PropertyNames.OffsetPosition, upPath, up))
            timeline.AddEvent(60f, e);
        using (var e = EventData.AssignPathAnimation(0f, Easing.EaseLinear, 0, 0f, PropertyNames.Dissolve, fadePath, fade))
            timeline.AddEvent(60f, e);
        using (var e = EventData.AnimateTrack(0f, Easing.EaseLinear, 0, 0f, PropertyNames.Dissolve, dissolve, fade))
            timeline.AddEvent(60f, e);
        timeline.Apply(1f, context, holder);

        var keys = new[] { up, TrackKey.Null, fade };
        var values = new TrackValues[3];
        holder.GetValues(keys, values, 3);
        Check(values[0].Dissolve == null, "up has no dissolve");
        Check(values[1].Dissolve == null && values[1].Position == null, "null key yields empty values");
        Check(values[2].Dissolve is { } d && Math.Abs(d - 0.5f) < 1e-5f, $"fade dissolve is {values[2].Dissolve}");

        var queries = new[] { new PathQuery(up, 0.25f), new PathQuery(fade, 1f), new PathQuery(TrackKey.Null, 0.5f) };
        var paths = new TrackPathValues[3];
        holder.GetPathValues(queries, paths, 3, context);
        var single = holder.GetTrack(up).GetPathValues(0.25f, context);
        Check(paths[0].OffsetPosition == single.OffsetPosition, $"up path {paths[0].OffsetPosition} matches {single.OffsetPosition}");
        Check(paths[0].OffsetPosition is { } p && Math.Abs(p.Y - 2.5f) < 1e-5f, $"up path is {paths[0].OffsetPosition}");
        Check(paths[1].Dissolve is { } f && Math.Abs(f) < 1e-5f, $"fade path at 1 is {paths[1].Dissolve}");
        Check(paths[2].OffsetPosition == null && paths[2].Dissolve == null, "null key yields empty path values");

        CheckThrows<ArgumentOutOfRangeException>(() => holder.GetValues(keys, new TrackValues[1], 3), "short results rejected");
    }

    private static void PointDefinitionBatchTest()
    {
        using var context = new BaseProviderContext();
        using var fade = BasePointDefinition.Parse("[[0, 0], [10, 1]]", TracksValueType.Float, context);
        using var move = BasePointDefinition.Parse("[[0, 0, 0, 0], [0, 4, 0, 1]]", TracksValueType.Vector3, context);
        var definitions = new BasePointDefinition?[] { fade, move, null, fade };
        var times = new[] { 0.5f, 0.25f, 0.5f, 2f };
        var results = new TracksValue[4];
        var isLast = new bool[4];
        BasePointDefinition.InterpolateBatch(definitions, times, results, isLast, 4, context);

        for (var i = 0; i < definitions.Length; i++)
        {
            if (definitions[i] is not { } definition)
                continue;
            var expected = definition.Interpolate(times[i], context, out var expectedLast);
            Check(results[i].Equals(expected) && isLast[i] == expectedLast,
                $"entry {i}: {results[i]} / {isLast[i]} vs {expected} / {expectedLast}");
        }

        Check(Math.Abs(results[0].AsFloat() - 5f) < 1e-5f, $"fade at 0.5 is {results[0]}");
        Check(isLast[3] && !isLast[0], "only the sample past the last point is last");
        Check(results[2].Equals(default(TracksValue)) && !isLast[2], "a null definition yields default");

        Span<TracksValue> spanResults = stackalloc TracksValue[4];
        Span<bool> spanLast = stackalloc bool[4];
        BasePointDefinition.InterpolateBatch(definitions, times, spanResults, spanLast, context);
        Check(spanResults[1].Equals(results[1]), "span overload matches the array overload");
    }

    private static void TimelineBatchTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        var move = holder.AddTrack(new Track("move"));
        var idle = holder.AddTrack(new Track("idle"));

        using var position = BasePointDefinition.Parse("[[0, 0, 0, 0], [0, 10, 0, 1]]", TracksValueType.Vector3, context);
        using var fade = BasePointDefinition.Parse("[[1, 0], [0, 1]]", TracksValueType.Float, context);
        using var path = BasePointDefinition.Parse("[[0, 0, 0, 0], [4, 0, 0, 1]]", TracksValueType.Vector3, context);
        using var timeline = new TimelineCoroutineManager();
        using (var e = EventData.AnimateTrack(2f, Easing.EaseLinear, 0, 1f, PropertyNames.Position, position, move))
            timeline.AddEvent(60f, e);
        using (var e = EventData.AnimateTrack(4f, Easing.EaseLinear, 0, 0f, PropertyNames.Dissolve, fade, move))
            timeline.AddEvent(60f, e);
        using (var e = EventData.AssignPathAnimation(0f, Easing.EaseLinear, 0, 1f, PropertyNames.OffsetPosition, path, move))
            timeline.AddEvent(60f, e);

        var queries = new[]
        {
            new TimelineQuery(move, 0.5f, 0.5f), new TimelineQuery(move, 2f, 0.25f), new TimelineQuery(move, 9f, 1f),
            new TimelineQuery(idle, 2f, 0.5f), new TimelineQuery(TrackKey.Null, 2f, 0.5f)
        };
        var values = new TrackValues[queries.Length];
        var paths = new TrackPathValues[queries.Length];
        timeline.GetValues(queries, values, queries.Length, context);
        timeline.GetPathValues(queries, paths, queries.Length, context);

        var positionTarget = EventTarget.ByProperty(TracksEventKind.AnimateTrack, PropertyNames.Position);
        var dissolveTarget = EventTarget.ByProperty(TracksEventKind.AnimateTrack, PropertyNames.Dissolve);
        var pathTarget = EventTarget.ByProperty(TracksEventKind.AssignPathAnimation, PropertyNames.OffsetPosition);
        for (var i = 0; i < queries.Length; i++)
        {
            var q = queries[i];
            var expectedPosition = timeline.ValueAt(q.SongTime, q.TrackKey, positionTarget, context)?.AsVector3();
            var expectedDissolve = timeline.ValueAt(q.SongTime, q.TrackKey, dissolveTarget, context)?.AsFloat();
            var expectedPath = timeline.PathInterpolate(q.SongTime, q.TrackKey, pathTarget, q.PathTime, context)?.AsVector3();
            Check(values[i].Position == expectedPosition, $"query {i}: position {values[i].Position} vs {expectedPosition}");
            Check(values[i].Dissolve == expectedDissolve, $"query {i}: dissolve {values[i].Dissolve} vs {expectedDissolve}");
            Check(paths[i].OffsetPosition == expectedPath, $"query {i}: path {paths[i].OffsetPosition} vs {expectedPath}");
        }

        Check(values[0].Position == null, "before the first event there is no position");
        Check(values[1].Position is { } p && Math.Abs(p.Y - 5f) < 1e-5f, $"mid-event position is {values[1].Position}");
        Check(values[2].Dissolve is { } d && Math.Abs(d) < 1e-5f, $"held dissolve is {values[2].Dissolve}");
        Check(values[3].Position == null && paths[3].OffsetPosition == null, "a track without events is empty");
        Check(values[4].Position == null && paths[4].OffsetPosition == null, "a null key is empty");

        Span<TrackValues> spanValues = stackalloc TrackValues[queries.Length];
        timeline.GetValues(queries, spanValues, context);
        Check(spanValues[1].Position == values[1].Position, "span overload matches the array overload");
        CheckThrows<ArgumentOutOfRangeException>(() => timeline.GetValues(queries, new TrackValues[1], 3, context),
            "short results rejected");
    }

    private static void TimelineAddEventsTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        var key = holder.AddTrack(new Track("bulk"));
        using var low = BasePointDefinition.Parse("[[0.25, 0]]", TracksValueType.Float, context);
        using var high = BasePointDefinition.Parse("[[0.75, 0]]", TracksValueType.Float, context);
        using var first = EventData.AnimateTrack(0f, Easing.EaseLinear, 0, 0f, PropertyNames.Dissolve, low, key);
        using var second = EventData.AnimateTrack(0f, Easing.EaseLinear, 0, 2f, PropertyNames.Dissolve, high, key);

        using var timeline = new TimelineCoroutineManager();
        var ids = new EventId[3];
        timeline.AddEvents(60f, new EventData?[] { first, null, second }, ids, 3);
        Check(ids[0].IsValid && ids[2].IsValid && !ids[1].IsValid, "ids are valid except for the null entry");

        timeline.Apply(1f, context, holder);
        Check(holder.GetTrack(key).GetValues().Dissolve is { } a && Math.Abs(a - 0.25f) < 1e-5f, "first event active at 1");
        timeline.Apply(3f, context, holder);
        Check(holder.GetTrack(key).GetValues().Dissolve is { } b && Math.Abs(b - 0.75f) < 1e-5f, "second event active at 3");
        Check(timeline.RemoveEvent(ids[2]), "bulk ids can be removed");
        timeline.Apply(3f, context, holder);
        Check(holder.GetTrack(key).GetValues().Dissolve is { } c && Math.Abs(c - 0.25f) < 1e-5f, "first event active again");

        Span<EventId> spanIds = stackalloc EventId[1];
        timeline.AddEvents(60f, new EventData?[] { second }, spanIds);
        Check(spanIds[0].IsValid, "span form returns ids");
    }

    private static void SpanBatchTest()
    {
        using var context = new BaseProviderContext();
        using var floats = FloatPointDefinition.Parse("[[0, 0], [1, 1]]", context);
        using var vectors = Vector3PointDefinition.Parse("[[0, 0, 0, 0], [2, 4, 6, 1]]", context);
        using var colors = Vector4PointDefinition.Parse("[[0, 0, 0, 0, 0], [1, 1, 1, 1, 1]]", context);
        using var rotations = QuaternionPointDefinition.Parse("[[0, 0, 0, 0], [0, 90, 0, 1]]", context);
        ReadOnlySpan<float> times = stackalloc float[] { 0f, 0.5f, 1f };

        Span<float> f = stackalloc float[3];
        floats.InterpolateBatch(times, f, context);
        Check(Math.Abs(f[1] - 0.5f) < 1e-5f, $"float span value is {f[1]}");

        Span<Vector3> v = stackalloc Vector3[3];
        vectors.InterpolateBatch(times, v, context);
        Check(v[1] == vectors.InterpolateBatch(new[] { 0.5f }, context)[0], $"vector3 span value is {v[1]}");

        Span<Vector4> c = stackalloc Vector4[3];
        colors.InterpolateBatch(times, c, context);
        Check(c[2] == new Vector4(1, 1, 1, 1), $"vector4 span value is {c[2]}");

        Span<Quaternion> q = stackalloc Quaternion[3];
        rotations.InterpolateBatch(times, q, context);
        Check(q[2] == rotations.InterpolateBatch(new[] { 1f }, context)[0], $"quaternion span value is {q[2]}");

        using var holder = new TracksHolder();
        var key = holder.AddTrack(new Track("span"));
        using var path = BasePointDefinition.Parse("[[0, 0, 0, 0], [0, 10, 0, 1]]", TracksValueType.Vector3, context);
        using var timeline = new TimelineCoroutineManager();
        using (var e = EventData.AssignPathAnimation(0f, Easing.EaseLinear, 0, 0f, PropertyNames.OffsetPosition, path, key))
            timeline.AddEvent(60f, e);
        timeline.Apply(1f, context, holder);

        var track = holder.GetTrack(key);
        var results = new TrackPathValues[3];
        track.GetPathValues(times, results, context);
        Check(results[1].OffsetPosition == track.GetPathValues(0.5f, context).OffsetPosition, "track span path matches");

        var keys = new TrackValues[1];
        holder.GetValues(new[] { key }.AsSpan(), keys);
        Check(keys[0].OffsetPosition == null, "span holder values");

        using var map = PathPropertiesMap.Parse("{\"dissolve\": [[1, 0], [0, 1]]}", context);
        var mapResults = new TrackPathValues[2];
        PathPropertiesMap.GetValues(new PathPropertiesMap?[] { map, null }, new[] { 1f, 0f }, mapResults, context);
        Check(mapResults[0].Dissolve is { } m && Math.Abs(m) < 1e-5f && mapResults[1].Dissolve == null, "span map values");
    }

    private static void EasingParseTest()
    {
        Check(Easings.TryParse("easeInOutBack", out var back) && back == Easing.EaseInOutBack, "easeInOutBack");
        Check(Easings.TryParse("easeStep", out var step) && step == Easing.EaseStep, "easeStep");
        Check(!Easings.TryParse("easeNope", out var nope) && nope == Easing.EaseLinear, "unknown falls back to linear");
        Check(!Easings.TryParse("3", out _), "numeric names are rejected");
        Check(!Easings.TryParse(null, out _), "null is rejected");
        Check(Math.Abs(Easings.Evaluate(Easing.EaseLinear, 0.3f) - 0.3f) < 1e-6f, "linear evaluates");
    }

    private static void RuntimeVersion()
    {
        Check(TracksRuntime.Version.Length > 0, "version is not empty");
        Check(TracksRuntime.Version == "0.2.0", $"version is {TracksRuntime.Version}");
    }

    private static void InvalidPointDefinitionJson()
    {
        using var context = new BaseProviderContext();
        CheckThrows<TracksException>(() => FloatPointDefinition.Parse("[[0, 0],", context), "malformed json rejected");
        CheckThrows<TracksException>(() => FloatPointDefinition.Parse("[]", context), "empty array rejected");
        CheckThrows<TracksException>(() => Vector3PointDefinition.Parse("{\"x\": 1}", context), "object rejected");
    }

    private static void EventFromJsonTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        var key = holder.AddTrack(new Track("json"));

        var events = EventData.FromJson(
            "{\"b\": 1, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"json\", \"duration\": 1, \"time\": \"Ramp\"}}",
            60f, holder, context, "{\"Ramp\": [[0, 0], [1, 1]]}");
        try
        {
            Check(events.Length == 1, $"event count is {events.Length}");

            using var timeline = new TimelineCoroutineManager();
            var id = timeline.AddEvent(60f, events[0]);
            Check(id.TrackKey == key, "parsed event belongs to the track");

            // Beat 1 at 60 bpm starts at 1s and lasts 1s.
            timeline.Apply(1.5f, context, holder);
            var value = holder.GetTrack(key).GetValues().Time;
            Check(value.HasValue && Math.Abs(value.Value - 0.5f) < 1e-6f, $"applied value is {value}");
        }
        finally
        {
            foreach (var e in events) e.Dispose();
        }

        CheckThrows<TracksException>(
            () => EventData.FromJson(
                "{\"b\": 0, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"missing\", \"time\": [[0, 0]]}}",
                60f, holder, context),
            "missing track rejected");
    }

    private static void PathPropertiesMapTest()
    {
        using var context = new BaseProviderContext();
        using var map = PathPropertiesMap.Parse(
            "{\"offsetPosition\": \"Up\", \"myCustom\": [[0, 0], [5, 1]], \"dissolve\": null}",
            context,
            "{\"Up\": [[0, 0, 0, 0], [0, 10, 0, 1]]}",
            new Dictionary<string, TracksValueType> { ["myCustom"] = TracksValueType.Float });

        var offset = map.GetPathProperty(PropertyNames.OffsetPosition)!.Interpolate(0.5f, context);
        Check(offset.HasValue && offset.Value.AsVector3() == new Vector3(0f, 5f, 0f), $"offset is {offset}");
        Check(map.GetPathProperty("offsetPosition") != null, "built-in by string id");
        Check(map.GetPathProperty(PropertyNames.Dissolve)!.Interpolate(0.5f, context) == null, "null value skipped");

        var custom = map.GetPathProperty("myCustom")!.Interpolate(0.5f, context);
        Check(custom.HasValue && Math.Abs(custom.Value.AsFloat() - 2.5f) < 1e-6f, $"custom is {custom}");
        Check(map.GetPathProperty("nope") == null, "unknown id is null");

        CheckThrows<TracksException>(
            () => PathPropertiesMap.Parse("{\"myCustom\": [[0, 0]]}", context),
            "unregistered custom property rejected");
    }

    private static void BaseProviderContextTest()
    {
        using var context = new BaseProviderContext();
        context.SetFloat("baseCombo", 0.42f);
        var value = context.GetValue("baseCombo");
        Check(value.IsFloat, "baseCombo is a float");
        Check(Math.Abs(value.AsFloat() - 0.42f) < 1e-6f, "baseCombo round-trips");
        Check(context.TryGetValue("baseSongTime", out var songTime), "baseSongTime exists");
        Check(songTime.IsFloat, "baseSongTime is a float");

        context.SetVector3("baseHeadPosition", new Vector3(1f, 2f, 3f));
        Check(context.GetType("baseHeadPosition") == TracksValueType.Vector3, "baseHeadPosition type");
        var head = context.GetValue("baseHeadPosition").AsVector3();
        Check(head == new Vector3(1f, 2f, 3f), "baseHeadPosition round-trips");

        var flattened = context.GetValues("baseHeadPosition");
        Check(flattened.Length == 3, $"flattened vector3 has {flattened.Length} components");
        Check(flattened[2] == 3f, $"flattened vector3 data is [{string.Join(", ", flattened)}]");
    }

    private static void FloatPointDefinitionTest()
    {
        using var context = new BaseProviderContext();
        using var definition = FloatPointDefinition.Parse("[[0.0, 0.0], [1.0, 1.0]]", context);

        Check(definition.ValueType == TracksValueType.Float, "value type is float");
        Check(definition.Count == 2, $"count is {definition.Count}");
        Check(!definition.HasBaseProvider, "no base provider");
        var result = definition.InterpolateResult(0.5f, context);
        Check(Math.Abs(result.Value - 0.5f) < 1e-6f, $"midpoint is {result.Value}");

        context.SetFloat("baseCombo", 0.75f);
        using var providerDefinition = FloatPointDefinition.Parse("[[\"baseCombo\", 0.0]]", context);
        Check(providerDefinition.HasBaseProvider, "base provider detected");
        var providerValue = providerDefinition.Interpolate(0f, context).AsFloat();
        Check(Math.Abs(providerValue - 0.75f) < 1e-6f, $"base provider value is {providerValue}");
    }

    private static void Vector3PointDefinitionTest()
    {
        using var context = new BaseProviderContext();
        using var definition = Vector3PointDefinition.Parse("[[0.0, 0.0, 0.0, 0.0], [1.0, 2.0, 3.0, 1.0]]", context);
        Check(definition.Count == 2, "vector3 count");
        var value = definition.Interpolate(0.5f, context).AsVector3();
        Check(value == new Vector3(0.5f, 1f, 1.5f), $"vector3 midpoint is {value}");
    }

    private static void QuaternionPointDefinitionTest()
    {
        using var context = new BaseProviderContext();
        using var definition = QuaternionPointDefinition.Parse("[[0.0, 0.0, 0.0, 1.0], [0.0, 0.0, 0.0, 1.0]]", context);
        Check(definition.Count == 2, "quaternion count");
        var value = definition.Interpolate(0.5f, context).AsQuaternion();
        Check(value == Quaternion.Identity, $"quaternion midpoint is {value}");
    }

    private static void FloatBatchTest()
    {
        using var context = new BaseProviderContext();
        using var definition = FloatPointDefinition.Parse("[[0.0, 0.0], [1.0, 1.0]]", context);
        var samples = definition.InterpolateBatch(new[] { 0f, 0.25f, 0.5f, 1f }, context);
        Check(samples.Length == 4, "batch length");
        Check(Math.Abs(samples[1] - 0.25f) < 1e-6f, $"batch[1] is {samples[1]}");
        Check(Math.Abs(samples[2] - 0.5f) < 1e-6f, $"batch[2] is {samples[2]}");
    }

    private static void PathPropertyTest()
    {
        using var context = new BaseProviderContext();
        using var path = new PathProperty(TracksValueType.Float);
        using (var definition = BasePointDefinition.Parse("[[0.0, 0.0], [1.0, 1.0]]", TracksValueType.Float, context))
        {
            path.Init(definition);
        }

        Check(path.Type == TracksValueType.Float, "path type is float");
        Check(path.TryInterpolate(0.5f, context, out var value), "path has a value");
        Check(Math.Abs(value.AsFloat() - 0.5f) < 1e-6f, $"path midpoint is {value}");

        path.Time = 0.25f;
        Check(Math.Abs(path.Time - 0.25f) < 1e-6f, "path blend time round-trips");

        var batch = path.InterpolateBatch(new[] { 0f, 0.5f, 1f }, context);
        Check(batch.Length == 3, "path batch length");
        Check(batch[1]!.Value.AsFloat() is var mid && Math.Abs(mid - 0.5f) < 1e-6f, "path batch midpoint");
    }

    private static void TrackNameTest()
    {
        using var track = new Track("hello");
        Check(track.Name == "hello", $"name is {track.Name}");
        track.Name = "world";
        Check(track.Name == "world", "name update");
        track.Reset();
        Check(track.Name == "world", "reset keeps name");
    }

    private static void GameObjectCallbackTest()
    {
        using var track = new Track("callbacks");
        var events = new List<(IntPtr Ptr, bool Added)>();
        using var registration = track.RegisterGameObjectCallback((ptr, added) => events.Add((ptr, added)));

        var gameObject = new IntPtr(0x1234);
        track.RegisterGameObject(gameObject);
        Check(events.Count == 1, $"callback count is {events.Count}");
        Check(events.Count > 0 && events[0].Ptr == gameObject && events[0].Added, "added callback");

        track.UnregisterGameObject(gameObject);
        Check(events.Count == 2, "removed callback fired");
        Check(events.Count > 1 && !events[1].Added, "removed callback flag");
    }

    private static void TracksHolderTest()
    {
        using var holder = new TracksHolder();
        var track = new Track("first");
        var key = holder.AddTrack(track);
        Check(!key.IsNull, "track key is valid");
        Check(track.IsDisposed, "track ownership transferred");
        Check(holder.Count == 1, $"holder count is {holder.Count}");

        var borrowed = holder.GetTrackByName("first");
        Check(borrowed.Name == "first", "borrowed track name");
        borrowed.Name = "renamed";
        Check(holder.GetTrack(key).Name == "renamed", "borrowed track is mutable");

        Check(holder.TryGetTrackKey("renamed", out var lookedUp), "lookup by name");
        Check(lookedUp == key, "lookup returns the same key");
    }

    private static void PanicIsCaught()
    {
        using var holder = new TracksHolder();
        var first = new Track("duplicate");
        holder.AddTrack(first);

        var second = new Track("duplicate");
        CheckThrows<TracksException>(() => holder.AddTrack(second), "duplicate name throws");
        Check(second.IsDisposed, "failed track was consumed");
        Check(holder.Count == 1, "holder is still intact after the panic");

        // The native thread is still usable after the caught panic.
        Check(holder.GetTrackByName("duplicate").Name == "duplicate", "existing track still reachable");

        var third = new Track("fine");
        var key = holder.AddTrack(third);
        Check(!key.IsNull, "holder still accepts tracks after the panic");
        Check(holder.Count == 2, "holder count grew");

        // The error must not leak into the next call.
        Check(holder.GetTrack(key).Name == "fine", "new track is reachable");
    }

    private static void TimelineEventTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        var track = new Track("timeline");
        var key = holder.AddTrack(track);

        using var definition = BasePointDefinition.Parse(
            "[[0.0, 0.0], [1.0, 1.0]]", TracksValueType.Float, context);
        using var eventData = EventData.Create(
            1f, Easing.EaseLinear, 0, 0f,
            EventTarget.ByProperty(TracksEventKind.AnimateTrack, PropertyNames.Time),
            definition, key);

        using var timeline = new TimelineCoroutineManager();
        var id = timeline.AddEvent(60f, eventData);
        Check(id.IsValid, "event id is valid");
        Check(id.TrackKey == key, "event belongs to the track");

        var value = timeline.ValueAt(0.5f, key,
            EventTarget.ByProperty(TracksEventKind.AnimateTrack, PropertyNames.Time), context);
        Check(value.HasValue, "value at timeline is present");
        Check(Math.Abs(value!.Value.AsFloat() - 0.5f) < 1e-6f, $"timeline value is {value}");

        timeline.Apply(0.25f, context, holder);
        var trackValue = holder.GetTrack(key).GetValues().Time;
        Check(trackValue.HasValue, "apply wrote the track value");
        Check(Math.Abs(trackValue!.Value - 0.25f) < 1e-6f, $"applied value is {trackValue}");

        Check(timeline.RemoveEvent(id), "event removed");
        Check(!timeline.RemoveEvent(id), "second removal is a no-op");

        var clearId = timeline.AddEvent(60f, eventData);
        Check(clearId.IsValid, "second event added");
        Check(timeline.RemoveEventsBetween(key, 0f, 2f) == 1, "event removed by range");
        Check(timeline.PathBlend(0.5f, key,
            EventTarget.ByProperty(TracksEventKind.AssignPathAnimation, PropertyNames.Time)).Exists == false,
        "no path events were added");
    }

    private static void BaseProviderPanicTest()
    {
        // Unknown operation names are rejected by the native parser. When it
        // panics, the guard reports it instead of aborting the test process.
        using var context = new BaseProviderContext();
        try
        {
            using var definition = FloatPointDefinition.Parse(
                "[[0.0, 0.0], [\"baseCombo\", [0.5, \"opTotallyNotAnOperation\"], 1.0]]", context);
        }
        catch (TracksException exception)
        {
            Check(exception.Message.Length > 0, "panic message is not empty");
            return;
        }

        // If the native parser accepted it, the process still survived, which
        // is the property under test.
    }

    private static void AddEvents(TimelineCoroutineManager timeline, TracksHolder holder, BaseProviderContext context, string json)
    {
        foreach (var e in EventData.FromJson(json, 60f, holder, context))
        {
            timeline.AddEvent(60f, e);
            e.Dispose();
        }
    }

    private static void TrackValuesBatchTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        holder.AddTrack(new Track("a"));
        holder.AddTrack(new Track("b"));
        using var timeline = new TimelineCoroutineManager();
        AddEvents(timeline, holder, context,
            "{\"b\": 0, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"a\", \"duration\": 1, \"dissolve\": [[0, 0], [1, 1]]}}");
        AddEvents(timeline, holder, context,
            "{\"b\": 0, \"t\": \"AnimateTrack\", \"d\": {\"track\": \"b\", \"duration\": 1, \"offsetPosition\": [[0, 0, 0, 0], [0, 4, 0, 1]]}}");

        var a = holder.GetTrackByName("a");
        var b = holder.GetTrackByName("b");
        var batch = new TrackValuesBatch(new[] { a, b });
        Check(batch.Count == 2, "batch has two tracks");

        timeline.Apply(0.5f, context, holder);
        batch.Update();
        var aValues = batch[0];
        Check(aValues.Dissolve == a.GetValues().Dissolve, $"a matches single read: {aValues.Dissolve}");
        Check(batch[1].OffsetPosition == b.GetValues().OffsetPosition, $"b matches single read: {batch[1].OffsetPosition}");
        Check(batch[0].OffsetPosition == null, "a has no offset");

        timeline.Apply(0.75f, context, holder);
        batch.Update();
        Check(Math.Abs(batch[0].Dissolve!.Value - 0.75f) < 1e-6f, $"updated: {batch[0].Dissolve}");
        Check(Math.Abs(aValues.Dissolve!.Value - 0.5f) < 1e-6f, "a copied entry keeps its value");
    }

    private static void PathValuesBatchTest()
    {
        using var context = new BaseProviderContext();
        using var holder = new TracksHolder();
        holder.AddTrack(new Track("path"));
        using var timeline = new TimelineCoroutineManager();
        AddEvents(timeline, holder, context,
            "{\"b\": 0, \"t\": \"AssignPathAnimation\", \"d\": {\"track\": \"path\", \"offsetPosition\": [[0, 0, 0, 0], [0, 10, 0, 1]]}}");
        timeline.Apply(1f, context, holder);

        var track = holder.GetTrackByName("path");
        var times = new[] { 0f, 0.25f, 1f, 99f };
        var results = new TrackPathValues[4];
        track.GetPathValues(times, results, 3, context);
        for (var i = 0; i < 3; i++)
        {
            var single = track.GetPathValues(times[i], context);
            Check(results[i].OffsetPosition == single.OffsetPosition, $"track path {i}: {results[i].OffsetPosition} vs {single.OffsetPosition}");
        }
        Check(results[3].OffsetPosition == null, "entries past count are untouched");
        CheckThrows<ArgumentOutOfRangeException>(() => track.GetPathValues(times, results, 5, context), "count past the arrays is rejected");

        using var up = PathPropertiesMap.Parse("{\"offsetPosition\": [[0, 0, 0, 0], [0, 10, 0, 1]]}", context);
        using var fade = PathPropertiesMap.Parse("{\"dissolve\": [[1, 0], [0, 1]]}", context);
        var maps = new PathPropertiesMap?[] { up, null, fade };
        var mapResults = new TrackPathValues[3];
        PathPropertiesMap.GetValues(maps, new[] { 0.5f, 0.5f, 1f }, mapResults, 3, context);
        Check(mapResults[0].OffsetPosition == up.GetValues(0.5f, context).OffsetPosition, $"map 0: {mapResults[0].OffsetPosition}");
        Check(mapResults[1].OffsetPosition == null && mapResults[1].Dissolve == null, "null map gives empty values");
        Check(mapResults[2].Dissolve.HasValue && Math.Abs(mapResults[2].Dissolve!.Value) < 1e-6f, $"map 2: {mapResults[2].Dissolve}");
    }

    private static void BaseValueBatchTest()
    {
        using var context = new BaseProviderContext();
        context.SetFloat("baseEnergy", 0.25f);
        using var batch = new BaseValueBatch("baseSongTime", "baseEnergy", "baseHeadPosition");
        batch[0] = 12.5f;
        batch[2] = new Vector3(1f, 2f, 3f);
        context.SetValues(batch);

        Check(context.GetValue("baseSongTime").AsFloat() == 12.5f, "song time set");
        Check(context.GetValue("baseEnergy").AsFloat() == 0.25f, "unassigned slot is skipped");
        Check(context.GetValue("baseHeadPosition").AsVector3() == new Vector3(1f, 2f, 3f), "vector set");
        Check(batch[0].AsFloat() == 12.5f && batch.GetName(1) == "baseEnergy", "batch reads back");

        batch.Clear();
        batch[1] = 0.75f;
        context.SetValues(batch);
        Check(context.GetValue("baseSongTime").AsFloat() == 12.5f, "cleared slot is skipped");
        Check(context.GetValue("baseEnergy").AsFloat() == 0.75f, "energy updated");

        batch.Dispose();
        CheckThrows<ObjectDisposedException>(() => context.SetValues(batch), "disposed batch throws");
    }

    private static void OtherThreadErrorTest()
    {
        using var holder = new TracksHolder();
        holder.AddTrack(new Track("shared"));
        var key = holder.TryGetTrackKey("shared", out var k) ? k : default;

        // An error on another thread bumps the shared counter, but its message stays on
        // that thread, so this thread's next call must not throw.
        Exception? otherThreadError = null;
        var thread = new System.Threading.Thread(() =>
        {
            try { holder.AddTrack(new Track("shared")); }
            catch (TracksException exception) { otherThreadError = exception; }
        });
        thread.Start();
        thread.Join();

        Check(otherThreadError != null, "the other thread saw its own error");
        Check(holder.GetTrack(key).Name == "shared", "this thread's next call succeeds");
        CheckThrows<TracksException>(() => holder.AddTrack(new Track("shared")), "this thread still sees its own errors");
    }

    private static void GameObjectBufferTest()
    {
        using var track = new Track("objects");
        Check(track.GetGameObjects().Length == 0, "empty track has no objects");

        for (var i = 1; i <= 3; i++) track.RegisterGameObject(new IntPtr(i));
        var pointers = track.GetGameObjects();
        Check(pointers.Length == 3, $"all pointers returned: {pointers.Length}");
        Check(pointers[0] == new IntPtr(1) && pointers[2] == new IntPtr(3), "pointers copied in order");

        track.UnregisterGameObject(new IntPtr(2));
        pointers = track.GetGameObjects();
        Check(pointers.Length == 2 && pointers[1] == new IntPtr(3), "remaining objects in order");

        var buffer = new IntPtr[1];
        var count = track.GetGameObjects(ref buffer);
        Check(count == 2 && buffer.Length >= 2, $"buffer grew to fit: count {count}, length {buffer.Length}");
        var grown = buffer;
        track.UnregisterGameObject(new IntPtr(3));
        Check(track.GetGameObjects(ref buffer) == 1 && ReferenceEquals(grown, buffer), "large enough buffer is reused");

        var objects = new FakeTransform[0];
        using var managed = new Track("managed");
        managed.RegisterGameObject(new FakeTransform("m"));
        Check(managed.GetGameObjects(ref objects) == 1 && objects[0].Name == "m", "managed buffer overload");
    }

    private sealed class FakeTransform
    {
        public FakeTransform(string name) { Name = name; }
        public string Name { get; }
    }

    private static void FullCollect()
    {
        for (var i = 0; i < 3; i++)
        {
            GC.Collect();
            GC.WaitForPendingFinalizers();
        }
    }

    // Not inlined, so no local in the caller keeps the object reachable.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference RegisterTemporary(Track track, string name)
    {
        var gameObject = new FakeTransform(name);
        track.RegisterGameObject(gameObject);
        return new WeakReference(gameObject);
    }

    // Not inlined, so the returned array does not keep the unregistered object reachable.
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static string ReadAndUnregisterFirst(Track track)
    {
        var objects = track.GetGameObjects<FakeTransform>();
        track.UnregisterGameObject(objects[0]);
        return string.Join(",", Array.ConvertAll(objects, o => o.Name));
    }

    private static void ManagedGameObjectTest()
    {
        using var track = new Track("managed");
        var weak = RegisterTemporary(track, "a");
        var b = new FakeTransform("b");
        track.RegisterGameObject(b);
        track.RegisterGameObject(b); // already registered: no-op
        FullCollect();
        Check(weak.IsAlive, "registered object survives a GC with no caller reference");

        Check(ReadAndUnregisterFirst(track) == "a,b", "objects read back in order");
        FullCollect();
        Check(!weak.IsAlive, "unregistered object can be collected");
        var objects = track.GetGameObjects<FakeTransform>();
        Check(objects.Length == 1 && objects[0] == b, "remaining object read back");
        CheckThrows<InvalidCastException>(() => track.GetGameObjects<string>(), "wrong element type throws");

        using var raw = new Track("raw");
        raw.RegisterGameObject(new IntPtr(1234));
        CheckThrows<InvalidOperationException>(() => raw.GetGameObjects<FakeTransform>(), "raw pointer is not read back as an object");
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static void SubscribeAndDropReferences(TracksHolder holder, List<string> seen)
    {
        // Neither the borrowed wrapper nor the registration is kept by the caller.
        holder.GetTrackByName("callbacks").RegisterGameObjectCallback<FakeTransform>(
            (gameObject, added) => seen.Add($"{gameObject.Name}:{added}"));
    }

    private static void CallbackRootingTest()
    {
        using var holder = new TracksHolder();
        var seen = new List<string>();

        // Subscribed before the track moves into the holder, then the wrapper is consumed.
        var track = new Track("callbacks");
        track.RegisterGameObjectCallback<FakeTransform>((gameObject, added) => seen.Add($"early {gameObject.Name}:{added}"));
        holder.AddTrack(track);

        SubscribeAndDropReferences(holder, seen);
        FullCollect();

        var x = new FakeTransform("x");
        holder.GetTrackByName("callbacks").RegisterGameObject(x);
        holder.GetTrackByName("callbacks").UnregisterGameObject(x);
        Check(seen.Contains("early x:True") && seen.Contains("x:True") && seen.Contains("x:False"),
            $"both callbacks fired after GC: {string.Join(", ", seen)}");

        var registration = holder.GetTrackByName("callbacks").RegisterGameObjectCallback<FakeTransform>((g, a) => seen.Add("late"));
        registration.Dispose();
        holder.GetTrackByName("callbacks").RegisterGameObject(x);
        Check(!seen.Contains("late"), "a disposed registration stops firing");

        holder.GetTrackByName("callbacks").Reset();
        seen.Clear();
        holder.GetTrackByName("callbacks").RegisterGameObject(x);
        Check(seen.Count == 0, "reset removes callbacks");
        registration.Dispose(); // already gone: no-op
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static WeakReference[] FillHolder(TracksHolder holder)
    {
        holder.AddTrack(new Track("one"));
        holder.AddTrack(new Track("two"));
        var shared = new FakeTransform("shared");
        holder.GetTrackByName("one").RegisterGameObject(shared);
        holder.GetTrackByName("two").RegisterGameObject(shared);

        var owned = new Track("owned");
        var ownedObject = RegisterTemporary(owned, "owned object");
        owned.Dispose();
        return new[] { new WeakReference(shared), ownedObject };
    }

    private static void GameObjectReleaseTest()
    {
        var holder = new TracksHolder();
        var weak = FillHolder(holder);
        FullCollect();
        Check(!weak[1].IsAlive, "disposing an owned track releases its objects");
        Check(weak[0].IsAlive, "object on two holder tracks is alive");

        holder.GetTrackByName("one").Reset();
        FullCollect();
        Check(weak[0].IsAlive, "still alive while on the other track");

        holder.Dispose();
        FullCollect();
        Check(!weak[0].IsAlive, "disposing the holder releases its tracks' objects");
    }

    private static void HolderGrowthTest()
    {
        using var holder = new TracksHolder();
        var key = holder.AddTrack(new Track("first"));
        var x = new FakeTransform("x");
        var events = new List<string>();
        holder.GetTrack(key).RegisterGameObject(x);
        var registration = holder.GetTrackByName("first").RegisterGameObjectCallback<FakeTransform>(
            (gameObject, added) => events.Add($"{gameObject.Name}:{added}"));

        // Enough tracks that the holder reallocates and moves "first" in memory.
        for (var i = 0; i < 200; i++) holder.AddTrack(new Track("filler" + i));

        var objects = holder.GetTrack(key).GetGameObjects<FakeTransform>();
        Check(objects.Length == 1 && objects[0] == x, "object read back after the move");
        holder.GetTrackByName("first").UnregisterGameObject(x);
        Check(events.Contains("x:False"), $"callback fired after the move: {string.Join(", ", events)}");
        Check(holder.GetTrack(key).GetGameObjects<FakeTransform>().Length == 0, "object removed after the move");

        registration.Dispose();
        holder.GetTrack(key).RegisterGameObject(x);
        Check(!events.Contains("x:True"), "callback disposed after the move");
    }

    private static void Run(string name, Action test)
    {
        try
        {
            TracksRuntime.ClearError();
            test();
            Console.WriteLine($"PASS {name}");
        }
        catch (Exception exception)
        {
            _failures++;
            Console.WriteLine($"FAIL {name}: {exception.GetType().Name}: {exception.Message}");
        }
    }

    private static void Check(bool condition, string description)
    {
        if (!condition)
        {
            throw new Exception(description);
        }
    }

    private static void CheckThrows<T>(Action action, string description) where T : Exception
    {
        try
        {
            action();
        }
        catch (T)
        {
            return;
        }
        catch (Exception exception)
        {
            throw new Exception($"{description}: expected {typeof(T).Name}, got {exception.GetType().Name}", exception);
        }

        throw new Exception($"{description}: expected {typeof(T).Name}, nothing was thrown");
    }
}
