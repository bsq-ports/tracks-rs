using System;
using System.Collections.Generic;

namespace TracksRs.SmokeTests
{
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
                Check(value.HasValue && Math.Abs(value.Value.AsFloat() - 0.5f) < 1e-6f, $"applied value is {value}");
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
            Check(offset.HasValue && offset.Value.AsVector3() == new TracksVector3(0f, 5f, 0f), $"offset is {offset}");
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

            context.SetVector3("baseHeadPosition", new TracksVector3(1f, 2f, 3f));
            Check(context.GetType("baseHeadPosition") == TracksValueType.Vector3, "baseHeadPosition type");
            var head = context.GetValue("baseHeadPosition").AsVector3();
            Check(head == new TracksVector3(1f, 2f, 3f), "baseHeadPosition round-trips");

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
            Check(value == new TracksVector3(0.5f, 1f, 1.5f), $"vector3 midpoint is {value}");
        }

        private static void QuaternionPointDefinitionTest()
        {
            using var context = new BaseProviderContext();
            using var definition = QuaternionPointDefinition.Parse("[[0.0, 0.0, 0.0, 1.0], [0.0, 0.0, 0.0, 1.0]]", context);
            Check(definition.Count == 2, "quaternion count");
            var value = definition.Interpolate(0.5f, context).AsQuaternion();
            Check(value == TracksQuaternion.Identity, $"quaternion midpoint is {value}");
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
            Check(Math.Abs(trackValue!.Value.AsFloat() - 0.25f) < 1e-6f, $"applied value is {trackValue}");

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
}
