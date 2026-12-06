use std::ops::{Add, Div, Mul, Sub};
use bs_mapping_data::animation::ModifierOperation;

/// Extension trait for bs-mapping-data's ModifierOperation
/// to allow applying the operation on values.
pub trait ModifierOperationExt {
    fn apply<T>(self, acc: T, value: T) -> T
    where
        Self: Sized + Copy,
        T: Add<Output = T> + Sub<Output = T> + Mul<Output = T> + Div<Output = T>;
}

impl ModifierOperationExt for ModifierOperation {
    #[inline]
    fn apply<T>(self, acc: T, value: T) -> T
    where
        Self: Sized + Copy,
        T: Add<Output=T> + Sub<Output=T> + Mul<Output=T> + Div<Output=T>,
    {
        match self {
            Self::OpNone => value,
            Self::OpAdd => acc + value,
            Self::OpSub => acc - value,
            Self::OpMul => acc * value,
            Self::OpDiv => acc / value,
        }
    }
}
