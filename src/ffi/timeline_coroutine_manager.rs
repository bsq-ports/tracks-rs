use crate::animation::events::{EventData, EventType};
use crate::animation::timeline_coroutine_manager::{EventId, TimelineCoroutineManager};
use crate::animation::tracks_holder::TracksHolder;
use crate::base_provider_context::BaseProviderContext;
use crate::ffi::event_data::{CEventType, c_event_type_to_rust};
use crate::ffi::property::CValueNullable;
use crate::animation::track::{PathPropertyHandle, ValuePropertyHandle};
use crate::ffi::track::{CPathPropertiesValues, CPropertiesValues, TrackKeyFFI};

/// Identifies an event added with `timeline_add_event`.
#[repr(C)]
#[derive(Clone, Copy)]
pub struct CEventId {
    pub track_key: TrackKeyFFI,
    pub id: u64,
}

impl CEventId {
    /// Returned when an event could not be added. Never a valid id.
    fn invalid() -> Self {
        Self {
            track_key: TrackKeyFFI::null(),
            id: u64::MAX,
        }
    }
}

impl From<EventId> for CEventId {
    fn from(id: EventId) -> Self {
        Self {
            track_key: id.0.into(),
            id: id.1,
        }
    }
}

impl From<CEventId> for EventId {
    fn from(id: CEventId) -> Self {
        EventId(id.track_key.into(), id.id)
    }
}

/// Creates a new, empty `TimelineCoroutineManager` and returns a raw pointer to it.
/// The caller is responsible for freeing the memory using `destroy_timeline_coroutine_manager`.
#[unsafe(no_mangle)]
pub extern "C" fn create_timeline_coroutine_manager() -> *mut TimelineCoroutineManager {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "create_timeline_coroutine_manager",
        std::ptr::null_mut(),
        || Box::into_raw(Box::new(TimelineCoroutineManager::new())),
    )
}

/// Destroys a `TimelineCoroutineManager` instance, freeing its memory.
///
/// # Safety
/// - `manager` must be a pointer previously returned by `create_timeline_coroutine_manager` and not already freed.
/// - Passing a null pointer is a no-op.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn destroy_timeline_coroutine_manager(
    manager: *mut TimelineCoroutineManager,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("destroy_timeline_coroutine_manager", (), || {
        if manager.is_null() {
            return;
        }
        unsafe {
            let _ = Box::from_raw(manager);
        }
    })
}

/// Adds an event to the timeline and returns its id, to remove it with `timeline_remove_event`.
/// Events can be added in any order, at any time.
/// When two events on the same property start at the same time, the one added later wins.
/// Returns an invalid id (null track key, `id == UINT64_MAX`) if a pointer is null.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
/// - `event_data` must be a pointer returned by `event_data_to_rust`. The data is cloned, so the caller retains ownership.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_add_event(
    manager: *mut TimelineCoroutineManager,
    bpm: f32,
    event_data: *const EventData,
) -> CEventId {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_add_event", CEventId::invalid(), || {
        if manager.is_null() || event_data.is_null() {
            return CEventId::invalid();
        }

        unsafe { (*manager).add_event(bpm, (*event_data).clone()).into() }
    })
}

/// Adds `len` events in one call: `out_ids[i]` receives the id of `events[i]`, or an invalid id
/// if that entry is null. Same rules as `timeline_add_event`; when two events on one property
/// start at the same time, the later entry wins.
///
/// Does nothing if `manager`, `events` or `out_ids` is null.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
/// - `events` must point to `len` entries, each null or a pointer returned by `event_data_to_rust`.
///   The data is cloned, so the caller retains ownership.
/// - `out_ids` must point to `len` writable `CEventId`s.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_add_events(
    manager: *mut TimelineCoroutineManager,
    bpm: f32,
    events: *const *const EventData,
    len: usize,
    out_ids: *mut CEventId,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_add_events", (), || {
        if manager.is_null() || events.is_null() || out_ids.is_null() {
            return;
        }
        let manager = unsafe { &mut *manager };
        let events = unsafe { std::slice::from_raw_parts(events, len) };
        let out_ids = unsafe { std::slice::from_raw_parts_mut(out_ids, len) };
        for (slot, &event) in out_ids.iter_mut().zip(events) {
            *slot = match unsafe { event.as_ref() } {
                Some(event) => manager.add_event(bpm, event.clone()).into(),
                None => CEventId::invalid(),
            };
        }
    })
}

/// Removes the event with `id`, as returned by `timeline_add_event`.
/// Returns false if it was already removed or never existed.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_remove_event(
    manager: *mut TimelineCoroutineManager,
    id: CEventId,
) -> bool {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_remove_event", false, || {
        if manager.is_null() {
            return false;
        }

        unsafe { (*manager).remove_event(id.into()) }
    })
}

/// Removes every event on every property of `track_key` that starts in `start_song_time..=end_song_time`.
/// Returns how many events were removed.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_remove_events_between(
    manager: *mut TimelineCoroutineManager,
    track_key: TrackKeyFFI,
    start_song_time: f32,
    end_song_time: f32,
) -> u32 {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_remove_events_between", 0u32, || {
        if manager.is_null() {
            return 0;
        }

        unsafe {
            (*manager).remove_events_between(
                track_key.into(),
                start_song_time.into(),
                end_song_time.into(),
            ) as u32
        }
    })
}

/// Removes every event. Properties stay as they are until something else writes them.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_clear(manager: *mut TimelineCoroutineManager) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_clear", (), || {
        if manager.is_null() {
            return;
        }

        unsafe { (*manager).clear() }
    })
}

/// Writes the state at `song_time` into every property that has events.
/// Can be called with any time, in any order, so it can be used to seek backwards.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
/// - `context` must be a valid pointer to a `BaseProviderContext`.
/// - `tracks_holder` must be a valid pointer to a `TracksHolder` containing every track used by the events.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_apply(
    manager: *const TimelineCoroutineManager,
    song_time: f32,
    context: *const BaseProviderContext,
    tracks_holder: *mut TracksHolder,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_apply", (), || {
        if manager.is_null() || context.is_null() || tracks_holder.is_null() {
            return;
        }

        unsafe {
            (*manager).apply(song_time.into(), &*context, &mut *tracks_holder);
        }
    })
}

/// The blend state of a path property at a song time. See `timeline_path_blend`.
#[repr(C)]
#[derive(Default)]
pub struct CPathBlend {
    /// Whether any event ever targets this path property. The other fields are only meaningful if true.
    pub exists: bool,
    /// Whether a previous path is still being blended from.
    pub has_prev_point: bool,
    /// Whether there is an active path. False before the first event or after a null event.
    pub has_point: bool,
    /// Eased blend from the previous path to the active one.
    pub interpolate_time: f32,
}

/// Value of an animated property at `song_time`, without writing to any track.
/// Returns a value with `has_value == false` if no event is active, the active event has no
/// point data, `property` is not an `AnimateTrack` event type, or a pointer is null.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
/// - `property` must be a valid pointer to a `CEventType` with a valid property id (see `c_event_type_to_rust`).
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_value_at(
    manager: *const TimelineCoroutineManager,
    song_time: f32,
    track_key: TrackKeyFFI,
    property: *const CEventType,
    context: *const BaseProviderContext,
) -> CValueNullable {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_value_at", unsafe { std::mem::zeroed() }, || {
        if manager.is_null() || property.is_null() || context.is_null() {
            return CValueNullable::default();
        }

        unsafe {
            let EventType::AnimateTrack(handle) = c_event_type_to_rust(&*property) else {
                return CValueNullable::default();
            };

            (*manager)
                .value_at(song_time.into(), track_key.into(), &handle, &*context)
                .into()
        }
    })
}

/// Samples a path property at `song_time` (the state of the blend) at the object's lifetime `path_time`.
/// Works the same as `path_property_interpolate`. Returns a value with `has_value == false` if there is
/// no active path, `property` is not an `AssignPathAnimation` event type, or a pointer is null.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
/// - `property` must be a valid pointer to a `CEventType` with a valid property id (see `c_event_type_to_rust`).
/// - `context` must be a valid pointer to a `BaseProviderContext`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_path_interpolate(
    manager: *const TimelineCoroutineManager,
    song_time: f32,
    track_key: TrackKeyFFI,
    property: *const CEventType,
    path_time: f32,
    context: *const BaseProviderContext,
) -> CValueNullable {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch(
        "timeline_path_interpolate",
        unsafe { std::mem::zeroed() },
        || {
            if manager.is_null() || property.is_null() || context.is_null() {
                return CValueNullable::default();
            }

            unsafe {
                let EventType::AssignPathAnimation(handle) = c_event_type_to_rust(&*property)
                else {
                    return CValueNullable::default();
                };

                (*manager)
                    .path_at(song_time.into(), track_key.into(), &handle)
                    .and_then(|snapshot| snapshot.interpolate(path_time, &*context))
                    .into()
            }
        },
    )
}

/// Blend state of a path property at `song_time`. `exists` is false if no event ever targets
/// the property, `property` is not an `AssignPathAnimation` event type, or a pointer is null.
///
/// # Safety
/// - `manager` must be a valid pointer to a `TimelineCoroutineManager`.
/// - `property` must be a valid pointer to a `CEventType` with a valid property id (see `c_event_type_to_rust`).
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_path_blend(
    manager: *const TimelineCoroutineManager,
    song_time: f32,
    track_key: TrackKeyFFI,
    property: *const CEventType,
) -> CPathBlend {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_path_blend", unsafe { std::mem::zeroed() }, || {
        if manager.is_null() || property.is_null() {
            return CPathBlend::default();
        }

        unsafe {
            let EventType::AssignPathAnimation(handle) = c_event_type_to_rust(&*property) else {
                return CPathBlend::default();
            };

            match (*manager).path_at(song_time.into(), track_key.into(), &handle) {
                Some(snapshot) => CPathBlend {
                    exists: true,
                    has_prev_point: snapshot.prev_point.is_some(),
                    has_point: snapshot.point.is_some(),
                    interpolate_time: snapshot.interpolate_time,
                },
                None => CPathBlend::default(),
            }
        }
    })
}

/// One request for the timeline batch queries: a track, the song time to evaluate its events at,
/// and, for path queries, the object's lifetime time on the path.
#[repr(C)]
#[derive(Clone, Copy)]
pub struct CTimelineQuery {
    pub track_key: TrackKeyFFI,
    pub song_time: f32,
    pub path_time: f32,
}

/// Evaluates the value properties of many (track, song time) pairs in one call: `out[i]` receives
/// what `timeline_apply` at `queries[i].song_time` would leave in the built-in properties of
/// `queries[i].track_key`. A property that no event targets, or whose active event has no point
/// data, is empty. `path_time` is ignored. Named (non built-in) properties are not reported.
///
/// Does nothing if a pointer is null.
///
/// # Safety
/// - `manager` must be null or a valid pointer to a `TimelineCoroutineManager`.
/// - `context` must be null or a valid pointer to a `BaseProviderContext`.
/// - `queries` must point to `len` readable entries, and `out` to `len` writable `CPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_get_values_batch(
    manager: *const TimelineCoroutineManager,
    queries: *const CTimelineQuery,
    len: usize,
    context: *const BaseProviderContext,
    out: *mut CPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_get_values_batch", (), || {
        let (Some(manager), Some(context)) = (unsafe { manager.as_ref() }, unsafe { context.as_ref() })
        else {
            return;
        };
        if queries.is_null() || out.is_null() {
            return;
        }
        let queries = unsafe { std::slice::from_raw_parts(queries, len) };
        let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
        for (slot, query) in out.iter_mut().zip(queries) {
            let mut values = CPropertiesValues::default();
            for (handle, value) in
                manager.track_values_at(query.song_time.into(), query.track_key.into(), context)
            {
                if let ValuePropertyHandle::ById(name) = handle {
                    values.set(*name, value);
                }
            }
            *slot = values;
        }
    })
}

/// Samples the path properties of many (track, song time, lifetime) triples in one call: `out[i]`
/// receives the built-in path properties of `queries[i].track_key`, with each path's blend state at
/// `queries[i].song_time` sampled at `queries[i].path_time`, as `timeline_path_interpolate` would.
/// A path property that no event targets, or with no active path, is empty.
///
/// Does nothing if a pointer is null.
///
/// # Safety
/// - `manager` must be null or a valid pointer to a `TimelineCoroutineManager`.
/// - `context` must be null or a valid pointer to a `BaseProviderContext`.
/// - `queries` must point to `len` readable entries, and `out` to `len` writable `CPathPropertiesValues`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn timeline_get_path_values_batch(
    manager: *const TimelineCoroutineManager,
    queries: *const CTimelineQuery,
    len: usize,
    context: *const BaseProviderContext,
    out: *mut CPathPropertiesValues,
) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("timeline_get_path_values_batch", (), || {
        let (Some(manager), Some(context)) = (unsafe { manager.as_ref() }, unsafe { context.as_ref() })
        else {
            return;
        };
        if queries.is_null() || out.is_null() {
            return;
        }
        let queries = unsafe { std::slice::from_raw_parts(queries, len) };
        let out = unsafe { std::slice::from_raw_parts_mut(out, len) };
        for (slot, query) in out.iter_mut().zip(queries) {
            let mut values = CPathPropertiesValues::default();
            for (handle, snapshot) in
                manager.track_paths_at(query.song_time.into(), query.track_key.into())
            {
                if let PathPropertyHandle::ById(name) = handle {
                    values.set(*name, snapshot.interpolate(query.path_time, context));
                }
            }
            *slot = values;
        }
    })
}
