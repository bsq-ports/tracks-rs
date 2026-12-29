pub mod base_point_data;
pub mod basic_point_data;
pub mod quaternion_point_data;

use bs_mapping_data::easing::NoodleEasing;
use crate::base_provider_context::BaseProviderContext;

// Generic trait for point data
pub trait PointDataLike<T>: Clone {
    fn get_easing(&self) -> NoodleEasing;
    fn has_base_provider(&self) -> bool;
    fn get_point(&self, context: &BaseProviderContext) -> T;
    fn get_time(&self) -> f32;
}
