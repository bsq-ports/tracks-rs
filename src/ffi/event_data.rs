use std::ffi::{CStr, c_char};
use std::ptr;
use bs_mapping_data::easing::NoodleEasing;
use crate::animation::events::{EventData, EventType};
use crate::animation::track::{PathPropertyHandle, PropertyNames, ValuePropertyHandle};
use crate::ffi::track::TrackKeyFFI;
use crate::point_definition::base_point_definition::BasePointDefinition;

// Type-safe enum for event types
#[repr(C)]
pub struct CEventData {
    /// duration in beats
    pub raw_duration: f32,
    pub easing: NoodleEasing,
    pub repeat: u32,
    /// start time on the song clock, in seconds
    pub start_time: f32,

    pub event_type: CEventType,
    pub track_key: TrackKeyFFI,

    /// nullable pointer to BasePointDefinition
    pub point_data_ptr: *const BasePointDefinition,
}

#[repr(u32)]
pub enum CEventTypeEnum {
    AnimateTrack = 0,
    AssignPathAnimation = 1,
}

#[repr(C)]
pub struct CEventType {
    pub ty: CEventTypeEnum,
    pub property_id: CEventPropertyId,
    pub property_id_type: CEventPropertyIdType,
}

#[repr(C)]
pub union CEventPropertyId {
    pub property_str: *const c_char,
    pub property_name: PropertyNames,
}

#[repr(C)]
pub enum CEventPropertyIdType {
    CString = 0,
    PropertyName = 1,
}

/// Converts a `CEventType` into a Rust `EventType`.
///
/// # Safety
/// - If `property_id_type` is `CString`, `property_id.property_str` must be a valid null-terminated pointer.
pub(crate) unsafe fn c_event_type_to_rust(c_event_type: &CEventType) -> EventType {
    unsafe {
        match c_event_type.ty {
            CEventTypeEnum::AnimateTrack => {
                let value_property_handle = match c_event_type.property_id_type {
                    CEventPropertyIdType::CString => {
                        let property_cstr = CStr::from_ptr(c_event_type.property_id.property_str);
                        ValuePropertyHandle::new(property_cstr.to_str().unwrap_or_default())
                    }
                    CEventPropertyIdType::PropertyName => {
                        ValuePropertyHandle::ById(c_event_type.property_id.property_name)
                    }
                };

                EventType::AnimateTrack(value_property_handle)
            }
            CEventTypeEnum::AssignPathAnimation => {
                let path_property_handle = match c_event_type.property_id_type {
                    CEventPropertyIdType::CString => {
                        let property_cstr = CStr::from_ptr(c_event_type.property_id.property_str);
                        PathPropertyHandle::new(property_cstr.to_str().unwrap_or_default())
                    }
                    CEventPropertyIdType::PropertyName => {
                        PathPropertyHandle::ById(c_event_type.property_id.property_name)
                    }
                };

                EventType::AssignPathAnimation(path_property_handle)
            }
        }
    }
}

/// Converts a `CEventData` into a Rust `EventData`.
/// Does not consume the input struct; returns an owned pointer to a newly allocated `EventData`.
///
/// # Safety
/// - `c_event_data` must be a valid, non-null pointer to a `CEventData`.
/// - Any C strings referenced inside `c_event_data` must be valid null-terminated pointers.
/// - The returned pointer is owned by the caller and must be freed by calling `event_data_dispose`.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn event_data_to_rust(c_event_data: *const CEventData) -> *mut EventData {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("event_data_to_rust", std::ptr::null_mut(), || {
        if c_event_data.is_null() {
            return ptr::null_mut();
        }
        unsafe {
            let c_event_data = &*c_event_data;

            let event_type = c_event_type_to_rust(&c_event_data.event_type);
            let track_key = c_event_data.track_key;
            let point_data = c_event_data.point_data_ptr.as_ref().cloned();

            let event_data = EventData {
                raw_duration: c_event_data.raw_duration.into(),
                easing: c_event_data.easing,
                repeat: c_event_data.repeat,
                start_song_time: c_event_data.start_time.into(),
                track_key: track_key.into(),
                point_data,
                property: event_type,
            };
            Box::into_raw(Box::new(event_data))
        }
    })
}

/// Dispose of an `EventData` previously returned by `event_data_to_rust`.
///
/// # Safety
/// - `event_data` must be a pointer previously returned by `event_data_to_rust` and not already freed.
/// - Passing a null pointer is a no-op.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn event_data_dispose(event_data: *mut EventData) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("event_data_dispose", (), || {
        if event_data.is_null() {
            return;
        }
        unsafe {
            let _ = Box::from_raw(event_data);
        }
    })
}

/// Events parsed by `event_data_from_json`.
///
/// Each event is owned separately: free it with `event_data_dispose`.
/// Free the array itself with `event_data_list_free`.
#[repr(C)]
pub struct CEventDataList {
    /// `len` owned event pointers, each usable with `timeline_add_event`.
    pub events: *const *mut EventData,
    pub len: usize,
}

impl CEventDataList {
    fn empty() -> Self {
        CEventDataList {
            events: ptr::null(),
            len: 0,
        }
    }
}

/// Parse one V3 Heck event (`{"b": .., "t": "AnimateTrack" | "AssignPathAnimation", "d": {..}}`)
/// from a NUL-terminated UTF-8 JSON document, without building `CEventData` on the caller side.
///
/// The event may target several tracks and animate several properties, so one `EventData`
/// is produced per (track, property) pair. Every referenced track must already be in `holder`,
/// and every animated property must be registered on it (built-in properties always are).
///
/// `named_point_defs_json` is the beatmap's `pointDefinitions` object
/// (`{ "name": [[...], ...] }`); it resolves properties written as a name. May be null.
///
/// On error returns an empty list (`events == NULL`, `len == 0`) and sets the last error
/// (see `tracks_rs_take_last_error`).
///
/// # Safety
/// - `event_json` must be a valid NUL-terminated C string.
/// - `named_point_defs_json` must be null or a valid NUL-terminated C string.
/// - `holder` and `context` must be valid pointers.
#[cfg(feature = "json")]
#[unsafe(no_mangle)]
pub unsafe extern "C" fn event_data_from_json(
    event_json: *const c_char,
    bpm: f32,
    holder: *mut crate::animation::tracks_holder::TracksHolder,
    context: *mut crate::base_provider_context::BaseProviderContext,
    named_point_defs_json: *const c_char,
) -> CEventDataList {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("event_data_from_json", CEventDataList::empty(), || {
        if event_json.is_null() || holder.is_null() || context.is_null() {
            crate::ffi::guard::set_last_error(
                "event_data_from_json: event_json, holder and context must not be null".to_owned(),
            );
            return CEventDataList::empty();
        }

        let parsed = (|| {
            let event = unsafe { crate::ffi::json::str_arg(event_json, "event_json") }?;
            let named = unsafe { crate::ffi::json::named_point_defs(named_point_defs_json) }?;
            let (holder, context) = unsafe { (&mut *holder, &mut *context) };
            EventData::from_json_str(event, bpm, holder, context, &named)
                .map_err(|error| error.to_string())
        })();

        match parsed {
            Ok(events) => {
                let events: Box<[*mut EventData]> = events
                    .into_iter()
                    .map(|event| Box::into_raw(Box::new(event)))
                    .collect();
                let len = events.len();
                CEventDataList {
                    events: Box::into_raw(events) as *const *mut EventData,
                    len,
                }
            }
            Err(message) => {
                crate::ffi::guard::set_last_error(format!("event_data_from_json: {message}"));
                CEventDataList::empty()
            }
        }
    })
}

/// Free the array of a list returned by `event_data_from_json`.
/// The events in it are not freed: dispose each with `event_data_dispose`.
///
/// # Safety
/// - `list` must have been returned by `event_data_from_json` and not already freed.
#[unsafe(no_mangle)]
pub unsafe extern "C" fn event_data_list_free(list: CEventDataList) {
    // Panic firewall: a Rust panic must never unwind into the host.
    crate::ffi::guard::catch("event_data_list_free", (), || {
        if list.events.is_null() {
            return;
        }
        drop(unsafe {
            Box::from_raw(ptr::slice_from_raw_parts_mut(
                list.events as *mut *mut EventData,
                list.len,
            ))
        });
    })
}
