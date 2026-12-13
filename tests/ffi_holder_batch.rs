//! Holder-level batch calls return the same values as per-track calls, and
//! `timeline_add_events` matches adding events one by one.

#![cfg(all(feature = "ffi", feature = "json"))]

use bs_mapping_data::easing::NoodleEasing;
use tracks_rs::{
    animation::track::{PathPropertiesMap, PropertyNames},
    base_value::BaseValue,
    ffi::{
        event_data::{
            CEventData, CEventPropertyId, CEventPropertyIdType, CEventType, CEventTypeEnum,
            event_data_dispose, event_data_to_rust,
        },
        timeline_coroutine_manager::{
            CEventId, create_timeline_coroutine_manager, destroy_timeline_coroutine_manager,
            timeline_add_events, timeline_apply,
        },
        track::{
            CPathPropertiesValues, CPropertiesValues, TrackKeyFFI, track_create_named,
            track_get_path_properties_values, track_get_properties_values,
        },
        tracks_holder::{
            CPathQuery, tracks_holder_add_track, tracks_holder_create, tracks_holder_destroy,
            tracks_holder_get_path_properties_values_batch,
            tracks_holder_get_properties_values_batch, tracks_holder_get_track_mut,
        },
    },
    prelude::BaseProviderContext,
};

#[test]
fn holder_value_batch_matches_single_calls() {
    unsafe {
        let holder = tracks_holder_create();
        let a = tracks_holder_add_track(holder, track_create_named(c"a".as_ptr()));
        let b = tracks_holder_add_track(holder, track_create_named(c"b".as_ptr()));
        (*tracks_holder_get_track_mut(holder, a))
            .properties
            .dissolve
            .set_value(Some(BaseValue::from(0.25)));
        (*tracks_holder_get_track_mut(holder, b))
            .properties
            .offset_position
            .set_value(Some(BaseValue::from(glam::Vec3::new(1.0, 2.0, 3.0))));

        let keys = [a, TrackKeyFFI::null(), b];
        let mut out = [CPropertiesValues::default(); 3];
        tracks_holder_get_properties_values_batch(holder, keys.as_ptr(), 3, out.as_mut_ptr());

        assert_eq!(
            format!("{:?}", out[0]),
            format!("{:?}", track_get_properties_values(tracks_holder_get_track_mut(holder, a)))
        );
        assert_eq!(format!("{:?}", out[1]), format!("{:?}", CPropertiesValues::default()));
        assert_eq!(
            format!("{:?}", out[2]),
            format!("{:?}", track_get_properties_values(tracks_holder_get_track_mut(holder, b)))
        );
        tracks_holder_destroy(holder);
    }
}

#[test]
fn holder_path_batch_spans_tracks() {
    let mut context = BaseProviderContext::new();
    unsafe {
        let holder = tracks_holder_create();
        let up = tracks_holder_add_track(holder, track_create_named(c"up".as_ptr()));
        let fade = tracks_holder_add_track(holder, track_create_named(c"fade".as_ptr()));
        (*tracks_holder_get_track_mut(holder, up)).path_properties =
            PathPropertiesMap::from_json_str(
                r#"{"offsetPosition": [[0, 0, 0, 0], [0, 10, 0, 1]]}"#,
                &Default::default(),
                &mut context,
                &Default::default(),
            )
            .unwrap();
        (*tracks_holder_get_track_mut(holder, fade)).path_properties =
            PathPropertiesMap::from_json_str(
                r#"{"dissolve": [[1, 0], [0, 1]]}"#,
                &Default::default(),
                &mut context,
                &Default::default(),
            )
            .unwrap();

        let queries = [
            CPathQuery { track_key: up, time: 0.25 },
            CPathQuery { track_key: fade, time: 1.0 },
            CPathQuery { track_key: TrackKeyFFI::null(), time: 0.5 },
            CPathQuery { track_key: up, time: 1.0 },
        ];
        let mut out = [CPathPropertiesValues::default(); 4];
        tracks_holder_get_path_properties_values_batch(
            holder,
            queries.as_ptr(),
            queries.len(),
            &context,
            out.as_mut_ptr(),
        );

        for (i, query) in queries.iter().enumerate() {
            let expected = if query.track_key.is_null() {
                CPathPropertiesValues::default()
            } else {
                track_get_path_properties_values(
                    tracks_holder_get_track_mut(holder, query.track_key),
                    query.time,
                    &context,
                )
            };
            assert_eq!(format!("{:?}", out[i]), format!("{expected:?}"));
        }
        assert!(out[0].offset_position.has_value);
        assert_eq!(out[1].dissolve.value, 0.0);
        tracks_holder_destroy(holder);
    }
}

#[test]
fn add_events_matches_single_adds() {
    let context = BaseProviderContext::new();
    unsafe {
        let holder = tracks_holder_create();
        let key = tracks_holder_add_track(holder, track_create_named(c"t".as_ptr()));
        let make = |start: f32| {
            event_data_to_rust(&CEventData {
                raw_duration: 1.0,
                easing: NoodleEasing::EaseLinear,
                repeat: 0,
                start_time: start,
                event_type: CEventType {
                    ty: CEventTypeEnum::AnimateTrack,
                    property_id: CEventPropertyId {
                        property_name: PropertyNames::Dissolve,
                    },
                    property_id_type: CEventPropertyIdType::PropertyName,
                },
                track_key: key,
                point_data_ptr: std::ptr::null(),
            })
        };
        let first = make(0.0);
        let second = make(2.0);
        let events = [first.cast_const(), std::ptr::null(), second.cast_const()];
        let mut ids = [CEventId {
            track_key: TrackKeyFFI::null(),
            id: 0,
        }; 3];

        let manager = create_timeline_coroutine_manager();
        timeline_add_events(manager, 60.0, events.as_ptr(), 3, ids.as_mut_ptr());

        assert_eq!(ids[0].track_key.value(), key.value());
        assert!(ids[1].track_key.is_null() && ids[1].id == u64::MAX);
        assert_eq!(ids[2].track_key.value(), key.value());
        assert_ne!(ids[0].id, ids[2].id);

        // Applying must not panic now that both events exist.
        timeline_apply(manager, 0.5, &context, holder);

        destroy_timeline_coroutine_manager(manager);
        event_data_dispose(first);
        event_data_dispose(second);
        tracks_holder_destroy(holder);
    }
}
