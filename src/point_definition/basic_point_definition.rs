use std::rc::Rc;
use bs_mapping_data::animation::{ModifierOperation, PointFlag, Spline};
use bs_mapping_data::easing::NoodleEasing;
use smallvec::SmallVec;

use crate::{
    base_provider_context::BaseProviderContext,
    base_value::WrapBaseValueType,
    modifiers::{ModifierValues, basic_modifier::BasicModifier},
    point_data::{PointDataLike, basic_point_data::BasicPointData},
    prelude::{AbstractValueProvider, ValueProvider},
    value_types::ValueType,
};

use super::PointDefinitionLike;

#[derive(Default, Debug, Clone)]
pub struct BasicPointDefinition<T: ValueType> {
    points: Rc<[BasicPointData<T>]>,
}

impl<T: ValueType> PointDefinitionLike<T> for BasicPointDefinition<T> {
    type Modifier = BasicModifier<T>;
    type PointData = BasicPointData<T>;

    fn get_count(&self) -> usize {
        self.points.len()
    }

    fn has_base_provider(&self) -> bool {
        self.points
            .iter()
            .any(|p| PointDataLike::has_base_provider(p))
    }

    fn interpolate_points(
        &self,
        l: &Self::PointData,
        r: &Self::PointData,
        _l_index: usize,
        _r_index: usize,
        time: f32,
        context: &BaseProviderContext,
    ) -> T {
        let point_l = PointDataLike::get_point(l, context);
        let point_r = PointDataLike::get_point(r, context);

        // like Heck, the flag on the right-hand point picks the interpolation
        if r.hsv_lerp {
            T::value_lerp_hsv(point_l, point_r, time)
        } else {
            T::value_lerp(point_l, point_r, time)
        }
    }

    fn create_modifier(
        values: SmallVec<[ValueProvider; 1]>,
        modifiers: Vec<BasicModifier<T>>,
        operation: ModifierOperation,
        context: &BaseProviderContext,
    ) -> BasicModifier<T> {
        let val: ModifierValues<T> = match values.as_slice() {
            // Single static value [T]
            [ValueProvider::Static(static_val)] if static_val.values.len() == T::VALUE_COUNT => {
                let values = &static_val.values;
                ModifierValues::Static(T::from_slice(values))
            }
            // Any other case is treated as dynamic and translated/padded at evaluation time.
            _ => {
                let count: usize = values.iter().map(|v| v.values(context).len()).sum();
                assert_eq!(
                    count,
                    T::VALUE_COUNT,
                    "modifier point must have {} numbers",
                    T::VALUE_COUNT
                );
                ModifierValues::Dynamic(values)
            }
        };
        Self::Modifier::new(val, modifiers, operation)
    }

    fn create_point_data(
        values: SmallVec<[ValueProvider; 1]>,
        modifiers: Vec<Self::Modifier>,
        flags: &[PointFlag],
        easing: NoodleEasing,
        spline: Option<&Spline>,
        context: &BaseProviderContext,
    ) -> Self::PointData {
        // If one value is present and it contains two floats, the first is the point value and the second is time.

        let (value, time) = match &values[..] {
            // [x, ..., y]
            [ValueProvider::Static(static_val)]
                if static_val.values.len() == T::VALUE_COUNT + 1 =>
            {
                let values = &static_val.values;
                let point = T::from_slice(&values[0..T::VALUE_COUNT]);
                let time = values[T::VALUE_COUNT];
                (ModifierValues::Static(point), time)
            }

            _ => {
                // get time from last provider last value
                // https://github.com/Aeroluna/Heck/blob/1dc9f470a7f8d3e64d0e3bc34e2f2279190eb8b8/Heck/Animation/PointDefinition/Vector3PointDefinition.cs#L80-L81
                let time = values.last()
                    .and_then(|vp| vp.values(context).last().copied())
                    .unwrap_or_else(|| panic!("Expected at least one value provider with at least {} values for point data, with the last one being time",
                        T::VALUE_COUNT + 1));

                (ModifierValues::Dynamic(values), time)
            }
        };

        let smooth = matches!(spline, Some(Spline::CatmullRom));

        let hsv_lerp = flags.contains(&PointFlag::LerpHSV);

        BasicPointData::new(value, time, smooth, modifiers, easing).with_hsv_lerp(hsv_lerp)
    }

    fn get_points(&self) -> &[Self::PointData] {
        &self.points
    }

    fn get_type(&self) -> WrapBaseValueType {
        T::base_type()
    }

    fn new(points: Vec<Self::PointData>) -> Self {
        Self {
            points: Rc::from(points),
        }
    }
}
