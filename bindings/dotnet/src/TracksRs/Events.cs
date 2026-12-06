using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using TracksRs.Interop;

#if NETSTANDARD2_0
using ArgumentNullException = TracksRs.Compat.ArgumentNullExceptionCompat;
#endif

namespace TracksRs
{
    /// <summary>
    /// Describes which property of which track an event targets, and whether the
    /// event animates a value property (<see cref="TracksEventKind.AnimateTrack"/>)
    /// or a path property (<see cref="TracksEventKind.AssignPathAnimation"/>).
    /// </summary>
    public readonly struct EventTarget
    {
        private readonly string? _propertyString;
        private readonly PropertyNames _propertyName;

        private EventTarget(TracksEventKind kind, string? propertyString, PropertyNames propertyName)
        {
            Kind = kind;
            _propertyString = propertyString;
            _propertyName = propertyName;
        }

        public TracksEventKind Kind { get; }

        /// <summary>Target a property by its string id (for example <c>position</c>).</summary>
        public static EventTarget ByName(TracksEventKind kind, string property)
        {
            ArgumentNullException.ThrowIfNull(property);
            if (property.Length == 0) throw new ArgumentException("Property id must not be empty.", nameof(property));
            return new EventTarget(kind, property, PropertyNames.UnknownPropertyName);
        }

        /// <summary>Target a well-known property by enum value.</summary>
        public static EventTarget ByProperty(TracksEventKind kind, PropertyNames property)
        {
            if (property == PropertyNames.UnknownPropertyName)
            {
                throw new ArgumentOutOfRangeException(nameof(property), property, "Unknown property name.");
            }
            return new EventTarget(kind, null, property);
        }

        internal NativeCEventType ToNative(out Utf8Handle? stringHandle)
        {
            var native = new NativeCEventType
            {
                Type = (NativeEventTypeKind)(uint)Kind,
            };

            if (_propertyString != null)
            {
                stringHandle = new Utf8Handle(_propertyString);
                native.PropertyString = stringHandle.Pointer;
                native.PropertyIdType = NativeCEventPropertyIdType.CString;
            }
            else
            {
                stringHandle = null;
                native.PropertyName = (uint)_propertyName;
                native.PropertyIdType = NativeCEventPropertyIdType.PropertyName;
            }

            return native;
        }

        public override string ToString() =>
            _propertyString != null
                ? $"{Kind}({_propertyString})"
                : $"{Kind}({_propertyName})";
    }

    /// <summary>
    /// An event ready to be handed to a <see cref="CoroutineManager"/> or
    /// <see cref="TimelineCoroutineManager"/>. The native side clones the data,
    /// so this object may be disposed (or reused) right after the call.
    /// </summary>
    public sealed class EventData : TracksNativeObject
    {
        private EventData(IntPtr handle) : base(handle, true) { }

        /// <summary>Create an event.</summary>
        /// <param name="duration">Duration in beats.</param>
        /// <param name="easing">Easing function.</param>
        /// <param name="repeat">How many times the event repeats.</param>
        /// <param name="startSongTime">Start time on the song clock, in seconds.</param>
        /// <param name="target">Property the event animates.</param>
        /// <param name="pointData">Optional point definition describing the animation.</param>
        /// <param name="trackKey">Track the event belongs to (required by the timeline manager).</param>
        public static EventData Create(
            float duration,
            Easing easing,
            uint repeat,
            float startSongTime,
            EventTarget target,
            BasePointDefinition? pointData = null,
            TrackKey trackKey = default)
        {
            var pointPointer = pointData?.DangerousHandle ?? IntPtr.Zero;
            var eventType = target.ToNative(out var stringHandle);
            try
            {
                var native = new NativeCEventData
                {
                    RawDuration = duration,
                    Easing = (NativeEasing)easing,
                    Repeat = repeat,
                    StartTime = startSongTime,
                    EventType = eventType,
                    TrackKey = new NativeTrackKey(trackKey.Value),
                    PointData = pointPointer,
                };

                var handle = NativeMethods.event_data_to_rust(native);
                GC.KeepAlive(pointData);
                TracksRuntime.CheckError();
                if (handle == IntPtr.Zero)
                {
                    throw new TracksException("Failed to create native event data.");
                }
                return new EventData(handle);
            }
            finally
            {
                stringHandle?.Dispose();
            }
        }

        /// <summary>Create an event that animates a value property.</summary>
        public static EventData AnimateTrack(
            float duration,
            Easing easing,
            uint repeat,
            float startSongTime,
            PropertyNames property,
            BasePointDefinition? pointData = null,
            TrackKey trackKey = default) =>
            Create(duration, easing, repeat, startSongTime,
                EventTarget.ByProperty(TracksEventKind.AnimateTrack, property), pointData, trackKey);

        /// <summary>Create an event that assigns a path animation.</summary>
        public static EventData AssignPathAnimation(
            float duration,
            Easing easing,
            uint repeat,
            float startSongTime,
            PropertyNames property,
            BasePointDefinition? pointData = null,
            TrackKey trackKey = default) =>
            Create(duration, easing, repeat, startSongTime,
                EventTarget.ByProperty(TracksEventKind.AssignPathAnimation, property), pointData, trackKey);

        /// <summary>
        /// Parse one V3 Heck event (<c>{"b": .., "t": "AnimateTrack" | "AssignPathAnimation", "d": {..}}</c>)
        /// natively from JSON text.
        /// </summary>
        /// <remarks>
        /// The event may target several tracks and animate several properties, so one
        /// <see cref="EventData"/> is returned per (track, property) pair. Every referenced
        /// track must already be in <paramref name="tracksHolder"/>, and every animated
        /// property must be registered on it (built-in properties always are).
        /// The caller owns and should dispose every returned event.
        /// </remarks>
        /// <param name="json">The event object.</param>
        /// <param name="bpm">Converts the event's beat time to song time.</param>
        /// <param name="tracksHolder">Holds the tracks the event targets.</param>
        /// <param name="context">Context used to parse point definitions.</param>
        /// <param name="namedPointDefinitions">
        /// The beatmap's <c>pointDefinitions</c> object (<c>{"name": [[...], ...]}</c>),
        /// resolving properties written as a name. May be null.
        /// </param>
        /// <exception cref="TracksException">The JSON is invalid or references something that does not exist.</exception>
        public static EventData[] FromJson(
            string json,
            float bpm,
            TracksHolder tracksHolder,
            BaseProviderContext context,
            string? namedPointDefinitions = null)
        {
            ArgumentNullException.ThrowIfNull(json);
            ArgumentNullException.ThrowIfNull(tracksHolder);
            ArgumentNullException.ThrowIfNull(context);

            var list = NativeMethods.event_data_from_json(
                json, bpm, tracksHolder.Handle, context.Handle, namedPointDefinitions);
            GC.KeepAlive(tracksHolder);
            GC.KeepAlive(context);

            try
            {
                if (list.Events == IntPtr.Zero)
                {
                    TracksRuntime.CheckError();
                    throw new TracksException("Failed to parse the event.");
                }

                var count = checked((int)list.Length.ToUInt64());
                var events = new EventData[count];
                for (var i = 0; i < count; i++)
                {
                    events[i] = new EventData(Marshal.ReadIntPtr(list.Events, i * IntPtr.Size));
                }
                return events;
            }
            finally
            {
                NativeMethods.event_data_list_free(list);
            }
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.event_data_dispose(handle);
    }

    /// <summary>
    /// Runs events one by one on the calling thread. Use <see cref="TimelineCoroutineManager"/>
    /// for deterministic, seekable playback instead.
    /// </summary>
    public sealed class CoroutineManager : TracksNativeObject
    {
        public CoroutineManager() : base(CreateManager(), true) { }

        private static IntPtr CreateManager()
        {
            var pointer = NativeMethods.create_coroutine_manager();
            TracksRuntime.CheckError();
            if (pointer == IntPtr.Zero)
            {
                throw new TracksException("Failed to create the native CoroutineManager.");
            }
            return pointer;
        }

        protected override void DestroyNative(IntPtr handle) => NativeMethods.destroy_coroutine_manager(handle);

        /// <summary>Start an event coroutine.</summary>
        public void StartEventCoroutine(
            float bpm,
            float songTime,
            BaseProviderContext context,
            TracksHolder tracksHolder,
            EventData eventData)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(tracksHolder);
            ArgumentNullException.ThrowIfNull(eventData);

            NativeMethods.start_event_coroutine(
                Handle, bpm, songTime, context.DangerousHandle, tracksHolder.DangerousHandle,
                eventData.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            GC.KeepAlive(tracksHolder);
            GC.KeepAlive(eventData);
            TracksRuntime.CheckError();
        }

        /// <summary>Poll running events and write their values into the tracks.</summary>
        public void PollEvents(float songTime, BaseProviderContext context, TracksHolder tracksHolder)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(tracksHolder);

            NativeMethods.poll_events(Handle, songTime, context.DangerousHandle, tracksHolder.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            GC.KeepAlive(tracksHolder);
            TracksRuntime.CheckError();
        }
    }

    /// <summary>
    /// A seekable timeline of events. Events may be added and removed at any
    /// time and applied at any song time, forwards or backwards.
    /// </summary>
    public sealed class TimelineCoroutineManager : TracksNativeObject
    {
        public TimelineCoroutineManager() : base(CreateManager(), true) { }

        private static IntPtr CreateManager()
        {
            var pointer = NativeMethods.create_timeline_coroutine_manager();
            TracksRuntime.CheckError();
            if (pointer == IntPtr.Zero)
            {
                throw new TracksException("Failed to create the native TimelineCoroutineManager.");
            }
            return pointer;
        }

        protected override void DestroyNative(IntPtr handle) =>
            NativeMethods.destroy_timeline_coroutine_manager(handle);

        /// <summary>
        /// Add an event and return its id. The event belongs to the track key
        /// stored in <paramref name="eventData"/>.
        /// </summary>
        public EventId AddEvent(float bpm, EventData eventData)
        {
            ArgumentNullException.ThrowIfNull(eventData);

            var id = NativeMethods.timeline_add_event(Handle, bpm, eventData.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(eventData);
            TracksRuntime.CheckError();
            var managed = new EventId(new TrackKey(id.TrackKey.Value), id.Id);
            if (!managed.IsValid)
            {
                throw new TracksException("Failed to add the event to the timeline.");
            }
            return managed;
        }

        /// <summary>Remove an event by id. Returns false if it no longer exists.</summary>
        public bool RemoveEvent(EventId id)
        {
            var removed = NativeMethods.timeline_remove_event(Handle, id.ToNative());
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return removed != 0;
        }

        /// <summary>Remove every event on a track's property in a song-time range.</summary>
        public uint RemoveEventsBetween(TrackKey trackKey, float startSongTime, float endSongTime)
        {
            var removed = NativeMethods.timeline_remove_events_between(
                Handle, new NativeTrackKey(trackKey.Value), startSongTime, endSongTime);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
            return removed;
        }

        /// <summary>Remove all events. Properties keep their current values until written again.</summary>
        public void Clear()
        {
            NativeMethods.timeline_clear(Handle);
            GC.KeepAlive(this);
            TracksRuntime.CheckError();
        }

        /// <summary>Write the state at <paramref name="songTime"/> into every animated property.</summary>
        public void Apply(float songTime, BaseProviderContext context, TracksHolder tracksHolder)
        {
            ArgumentNullException.ThrowIfNull(context);
            ArgumentNullException.ThrowIfNull(tracksHolder);

            NativeMethods.timeline_apply(
                Handle, songTime, context.DangerousHandle, tracksHolder.DangerousHandle);
            GC.KeepAlive(this);
            GC.KeepAlive(context);
            GC.KeepAlive(tracksHolder);
            TracksRuntime.CheckError();
        }

        /// <summary>
        /// Evaluate an animated value at <paramref name="songTime"/> without
        /// writing to any track. Returns null when no event is active.
        /// </summary>
        public TracksValue? ValueAt(
            float songTime,
            TrackKey trackKey,
            EventTarget target,
            BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var nativeTarget = target.ToNative(out var stringHandle);
            try
            {
                var result = NativeMethods.timeline_value_at(
                    Handle, songTime, new NativeTrackKey(trackKey.Value), nativeTarget,
                    context.DangerousHandle);
                GC.KeepAlive(this);
                GC.KeepAlive(context);
                TracksRuntime.CheckError();
                return result.HasValue == 0 ? (TracksValue?)null : TracksValue.FromNative(result.Value);
            }
            finally
            {
                stringHandle?.Dispose();
            }
        }

        /// <summary>
        /// Sample an active path animation at the object's lifetime time.
        /// Returns null when no path is active.
        /// </summary>
        public TracksValue? PathInterpolate(
            float songTime,
            TrackKey trackKey,
            EventTarget target,
            float pathTime,
            BaseProviderContext context)
        {
            ArgumentNullException.ThrowIfNull(context);

            var nativeTarget = target.ToNative(out var stringHandle);
            try
            {
                var result = NativeMethods.timeline_path_interpolate(
                    Handle, songTime, new NativeTrackKey(trackKey.Value), nativeTarget,
                    pathTime, context.DangerousHandle);
                GC.KeepAlive(this);
                GC.KeepAlive(context);
                TracksRuntime.CheckError();
                return result.HasValue == 0 ? (TracksValue?)null : TracksValue.FromNative(result.Value);
            }
            finally
            {
                stringHandle?.Dispose();
            }
        }

        /// <summary>Blend state of a path property at <paramref name="songTime"/>.</summary>
        public PathBlend PathBlend(float songTime, TrackKey trackKey, EventTarget target)
        {
            var nativeTarget = target.ToNative(out var stringHandle);
            try
            {
                var blend = NativeMethods.timeline_path_blend(
                    Handle, songTime, new NativeTrackKey(trackKey.Value), nativeTarget);
                GC.KeepAlive(this);
                TracksRuntime.CheckError();
                return new PathBlend(
                    blend.Exists != 0,
                    blend.HasPrevPoint != 0,
                    blend.HasPoint != 0,
                    blend.InterpolateTime);
            }
            finally
            {
                stringHandle?.Dispose();
            }
        }
    }

    internal static class TrackKeyExtensions
    {
        internal static NativeCEventId ToNative(this EventId id) =>
            new()
            {
                TrackKey = new NativeTrackKey(id.TrackKey.Value),
                Id = id.Id,
            };
    }
}
