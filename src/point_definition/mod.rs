pub mod base_point_definition;
pub mod basic_point_definition;
pub mod point_definition_interpolation;

// specific handling
pub mod quaternion_point_definition;
pub mod vector3_point_definition;

pub type FloatPointDefinition = basic_point_definition::BasicPointDefinition<f32>;
pub type Vector4PointDefinition = basic_point_definition::BasicPointDefinition<glam::Vec4>;

use std::str::FromStr;
#[cfg(feature = "json")]
use serde_json::Value as JsonValue;

#[cfg(feature = "json")]
use serde_json::json;

use bs_mapping_data::animation::{PointDefinitionKeyframesRef, ModifierValue, ModifierOperation};
use bs_mapping_data::animation::{Spline, PointFlag};
use bs_mapping_data::easing::{EasingFunction, NoodleEasing};
use smallvec::{smallvec, SmallVec};

use crate::base_provider_context::BaseProviderContext;
use crate::base_value::WrapBaseValueType;
use crate::modifiers::ModifierLike;
use crate::point_data::PointDataLike;
use crate::point_definition::point_helpers::json::FlagLike;
use crate::providers::ValueProvider;

#[derive(Clone, Copy, Debug, Eq, PartialEq, Hash)]
pub enum GroupType {
    /// Raw numeric or provider values.
    Value = 0,
    /// Flag strings (non-base strings), e.g. easing/flags.
    Flag = 1,
    /// Modifier groups (arrays) describing nested modifiers.
    Modifier = 2,
}

/// Point definitions are used to describe what happens over the course of an animation,
/// they are used slightly differently for different properties.
/// They consist of a collection of points over time.
pub trait PointDefinitionLike<T>: Default
where
    T: Default + Clone,
{
    type Modifier: ModifierLike<T>;
    type PointData: PointDataLike<T>;

    // Required methods common to all definitions
    fn get_count(&self) -> usize;
    fn has_base_provider(&self) -> bool;
    fn interpolate_points(
        &self,
        l: &Self::PointData,
        r: &Self::PointData,
        l_index: usize,
        r_index: usize,
        time: f32,
        context: &BaseProviderContext,
    ) -> T;
    fn create_modifier(
        values: SmallVec<[ValueProvider; 1]>,
        modifiers: Vec<Self::Modifier>,
        operation: ModifierOperation,
        context: &BaseProviderContext,
    ) -> Self::Modifier;
    fn create_point_data(
        values: SmallVec<[ValueProvider; 1]>,
        modifiers: Vec<Self::Modifier>,
        flags: &[PointFlag],
        easing: NoodleEasing,
        splint: Option<&Spline>,
        context: &BaseProviderContext,
    ) -> Self::PointData;
    // fn get_points_mut(&mut self) -> &mut Vec<PointData>;
    fn get_points(&self) -> &[Self::PointData];

    fn get_type(&self) -> WrapBaseValueType;

    fn new(points: Vec<Self::PointData>) -> Self;

    /// Deserializes a JSON value into a Modifier. This is used for parsing modifiers from JSON.
    #[cfg(feature = "json")]
    fn deserialize_modifier(list: &JsonValue, context: &mut BaseProviderContext) -> Self::Modifier {
        let mut modifiers: Option<Vec<Self::Modifier>> = None;
        let mut operation: Option<ModifierOperation> = None;
        let mut values: Option<SmallVec<[ValueProvider; 1]>> = None;

        // Group values similar to PointDefinition::group_values
        for group in group_values(list) {
            match group.0 {
                GroupType::Value => {
                    use crate::prelude::deserialize_values;

                    values = Some(deserialize_values(&group.1, context));
                }
                GroupType::Modifier => {
                    modifiers = Some(
                        group
                            .1
                            .iter()
                            .map(|m| Self::deserialize_modifier(m, context))
                            .collect(),
                    );
                }
                GroupType::Flag => {
                    operation = Some(ModifierOperation::from_str(group.1[0].as_str().unwrap()).unwrap());
                }
            }
        }

        // Create modifier with collected values
        Self::create_modifier(
            values.expect("No values found."),
            modifiers.unwrap_or_default(),
            operation.expect("No operation found."),
            context,
        )
    }

    /// Parses JSON text into a PointDefinition. See [`Self::parse`] for the accepted shapes.
    ///
    /// Errors on invalid JSON and on anything but a non-empty array.
    #[cfg(feature = "json")]
    fn parse_json_str(text: &str, context: &mut BaseProviderContext) -> Result<Self, String>
    where
        Self: Sized,
    {
        let value: JsonValue =
            serde_json::from_str(text).map_err(|error| format!("invalid JSON: {error}"))?;
        Self::try_parse(value, context)
    }

    /// Parses a JSON value into a PointDefinition.
    ///
    /// Accepted input shapes (compat with Heck spec):
    /// - An array of points: `[[p0], [p1], ...]` (each point is itself an array)
    /// - A single point shorthand: `[v0, v1, ...]` (top-level array that is not an array-of-arrays) — this will be treated as time `0`.
    ///
    /// Returns an empty definition on invalid input. Event readers should use
    /// [`Self::try_parse`] so they can discard the entire event on failure.
    #[cfg(feature = "json")]
    fn parse(value: JsonValue, context: &mut BaseProviderContext) -> Self
    where
        Self: Sized,
    {
        Self::try_parse(value, context).unwrap_or_default()
    }

    /// Reject missing keyframes before building points or registering providers.
    #[cfg(feature = "json")]
    fn try_parse(value: JsonValue, context: &mut BaseProviderContext) -> Result<Self, String>
    where
        Self: Sized,
    {
        let JsonValue::Array(mut array) = value else {
            return Err("point definition must be an array".to_owned());
        };
        let Some(first) = array.first() else {
            return Err("point definition cannot be an empty array".to_owned());
        };
        if let Some(index) = array.iter().position(JsonValue::is_null) {
            return Err(format!("null keyframe at index {index}"));
        }
        if !first.is_array() {
            // A flat value is a single point at time zero.
            array.push(json!(0));
            array = vec![JsonValue::Array(array)];
        }

        let mut points: Vec<Self::PointData> = Vec::new();
        for raw_point in &array {
            let mut easing = None;
            let mut spline = None;
            let mut modifiers: Option<Vec<Self::Modifier>> = None;
            let mut flags: SmallVec<[PointFlag; 4]> = SmallVec::new();
            let mut vals: Option<SmallVec<[ValueProvider; 1]>> = None;

            // Group the values and flags. (Assuming each raw_point has a structure similar to the C++ JSON)
            for group in group_values(raw_point) {
                match group.0 {
                    GroupType::Value => {
                        use crate::prelude::deserialize_values;

                        vals = Some(deserialize_values(&group.1, context));
                    }
                    GroupType::Modifier => {
                        modifiers = Some(
                            group
                                .1
                                .iter()
                                .map(|m| Self::deserialize_modifier(m, context))
                                .collect(),
                        );
                    }
                    GroupType::Flag => {
                        // Loads flags while also checking for easing and spline.
                        for value in group.1.iter() {
                            match FlagLike::from_value(value) {
                                Some(FlagLike::Easing(e)) if easing.is_none() => easing = Some(e),
                                Some(FlagLike::Spline(s)) if spline.is_none() => spline = Some(s),
                                Some(FlagLike::Flag(f)) => flags.push(f),
                                _ => {}
                            }
                        }

                    }
                }
            }

            // Create point data only if we have values
            let Some(vs) = vals else { continue };

            let point_data = Self::create_point_data(
                vs,
                modifiers.unwrap_or_default(),
                &flags,
                easing.unwrap_or(NoodleEasing::linear()),
                spline.as_ref(),
                context,
            );
            points.push(point_data);
        }

        Ok(Self::new(points))
    }

    fn load_modifier(
        raw: &ModifierValue,
        context: &mut BaseProviderContext,
    ) -> Self::Modifier {
        use crate::providers::load_values;
        assert!(!raw.operands.is_empty(), "No values found.");
        let values = load_values(&raw.operands, context);
        let modifiers: Vec<_> = raw.modifiers
            .iter()
            .map(|m| Self::load_modifier(m, context))
            .collect();

        Self::create_modifier(
            values,
            modifiers,
            raw.operation,
            context,
        )
    }

    /// Parses a PointDefinitionKeyframesRef into a PointDefinition
    ///
    /// Input shapes are enforced by the type which means this function
    /// can't return an Error
    fn from_keyframes(
        value: PointDefinitionKeyframesRef,
        context: &mut BaseProviderContext
    ) -> Self
    where
        Self: Sized,
    {
        use crate::providers::load_values;
        use point_helpers::Point;

        // turn the keyframes into a list of points.
        let array: SmallVec<[_; 2]> = match value {
            PointDefinitionKeyframesRef::SinglePoint(point) => {
                smallvec![Point::Single(point)]
            }
            PointDefinitionKeyframesRef::Points(points) => {
                points.iter().map(|p| Point::Full(p)).collect()
            }
        };

        let mut points: Vec<Self::PointData> = Default::default();
        for point in array {

            if point.values().is_empty() { continue }

            let time = point.time();
            let easing = point.easing();
            let spline = point.spline();
            let flags = point.flags();

            let mut values = load_values(point.values(), context);
            // insert time at the end of values
            // for crate_point_data to work.
            match values.last_mut() {
                Some(ValueProvider::Static(s)) => s.values.push(time),
                _ => values.push(ValueProvider::Static(crate::providers::r#static::StaticValues::new(smallvec![time], false))),
            }
            let modifiers = point
                .modifiers()
                .iter()
                .map(|m| Self::load_modifier(m, context))
                .collect();

            let point_data = Self::create_point_data(
                values,
                modifiers,
                flags,
                easing,
                spline,
                context,
            );
            points.push(point_data);
        }

        Self::new(points)
    }

    /// Interpolates every time in `times` into the matching slot of `out`, for sampling many objects at once.
    /// Unlike [`Self::interpolate`], it doesn't report whether each time is past the last point.
    ///
    /// # Panics
    /// If `times` and `out` have different lengths.
    fn interpolate_batch(&self, times: &[f32], out: &mut [T], context: &BaseProviderContext) {
        assert_eq!(
            times.len(),
            out.len(),
            "times and out must be the same length"
        );
        for (slot, &time) in out.iter_mut().zip(times) {
            *slot = self.interpolate(time, context).0;
        }
    }

    /// Interpolates the point definition at a given time, returning the interpolated value and a boolean indicating if it's the last point.
    /// The boolean is true if the time is at or beyond the last point, and false otherwise.
    fn interpolate(&self, interpolate_time: f32, context: &BaseProviderContext) -> (T, bool) {
        let points = self.get_points();

        if points.is_empty() {
            // last is FALSE in original code
            // https://github.com/Aeroluna/Heck/blob/master/Heck/Animation/PointDefinition/PointDefinition.cs
            return (T::default(), false);
        }

        let last_point = points.last().unwrap();
        if last_point.get_time() <= interpolate_time {
            return (last_point.get_point(context), true);
        }

        let first_point: &<Self as PointDefinitionLike<T>>::PointData = points.first().unwrap();
        if first_point.get_time() >= interpolate_time {
            return (first_point.get_point(context), false);
        }

        // first point at or after the time; the guards above keep it within 1..len
        let r = points.partition_point(|p| p.get_time() < interpolate_time);
        let l = r - 1;
        let point_l = &points[l];
        let point_r = &points[r];

        let time_delta = point_r.get_time() - point_l.get_time();
        let normal_time = if time_delta != 0.0 {
            (interpolate_time - point_l.get_time()) / (time_delta)
        } else {
            0.0
        };

        let eased_time = point_r.get_easing().interpolate(normal_time);
        (
            self.interpolate_points(point_l, point_r, l, r, eased_time, context),
            false,
        )
    }
}

mod point_helpers {
    use bs_mapping_data::animation::{ModifierValue, PointDef, PointFlag, PointValue, SinglePointDef, Spline};
    use bs_mapping_data::easing::NoodleEasing;

    #[cfg(feature = "json")]
    pub(crate) mod json {
        use std::str::FromStr;
        use super::*;
        use serde_json::Value as JsonValue;

        pub(crate) enum FlagLike {
            Easing(NoodleEasing),
            Spline(Spline),
            Flag(PointFlag),
        }

        impl FlagLike {
            /// tries to load a json value into a NoodleEasing, Spline, or PointFlag
            pub(crate) fn from_value(v: &JsonValue) -> Option<Self> {
                Some(match v.as_str()? {
                    e if e.starts_with("ease") => Self::Easing(NoodleEasing::from_str(e).ok()?),
                    s if s.starts_with("spline") => Self::Spline(Spline::from_str(s).ok()?),
                    f => Self::Flag(PointFlag::from_str(f).ok()?)
                })
            }
        }
    }
    /// Helper type since a single-point has a different
    /// type from a point in a list. (explicit time vs implicit)
    #[derive(Debug)]
    pub(crate) enum Point<'p> {
        Single(&'p SinglePointDef),
        Full(&'p PointDef),
    }
    impl<'p> Point<'p> {
        #[inline]
        pub(crate) fn values(&self) -> &[PointValue] {
            match self {
                Self::Single(p) => &p.values,
                Self::Full(p) => &p.values,
            }
        }
        #[inline]
        pub(crate) fn modifiers(&self) -> &[ModifierValue] {
            match self {
                Self::Single(p) => &p.modifiers,
                Self::Full(p) => &p.modifiers,
            }
        }
        #[inline]
        pub(crate) fn time(&self) -> f32 {
            match self {
                Self::Single(_) => 0.,
                Self::Full(p) => p.time,
            }
        }
        #[inline]
        pub(crate) fn easing(&self) -> NoodleEasing {
            match self {
                Self::Single(_) => None,
                Self::Full(p) => p.easing,
            }.unwrap_or(NoodleEasing::EaseLinear)
        }
        #[inline]
        pub(crate) fn spline(&self) -> Option<&Spline> {
            match self {
                Self::Single(_) => None,
                Self::Full(p) => p.spline.as_ref(),
            }
        }
        #[inline]
        pub(crate) fn flags(&self) -> &[PointFlag] {
            match self {
                Self::Single(_) => &[],
                Self::Full(p) => &p.flags,
            }
        }
    }
}

// Helper method to group values from a JSON value.
// In a more complete implementation, you'd examine the JSON structure.
#[cfg(feature = "json")]
fn group_values(value: &JsonValue) -> std::collections::HashMap<GroupType, Vec<&JsonValue>> {
    use std::collections::HashMap;

    let JsonValue::Array(array) = value else {
        return HashMap::new();
    };

    let mut result: HashMap<GroupType, Vec<&JsonValue>> = HashMap::new();
    for val in array {
        // group values by their type in the array
        let entry = match val {
            JsonValue::String(s) if !s.starts_with("base") => GroupType::Flag,
            JsonValue::Array(_) => GroupType::Modifier,
            _ => GroupType::Value,
        };
        result.entry(entry).or_default().push(val);
    }

    result
}
