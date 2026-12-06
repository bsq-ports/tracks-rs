use slotmap::{SlotMap, new_key_type};

use crate::animation::track::Track;

new_key_type! { pub struct TrackKey; }
#[cfg_attr(feature = "debug", derive(Debug))]
#[derive(Clone, Default)]
pub struct TracksHolder {
    // Using SlotMap as it provides stable keys and efficient storage
    // very fast lookups vs HashMap and avoids fragmentation issues of Vec
    tracks: SlotMap<TrackKey, Track>,
}

impl TracksHolder {
    pub fn new() -> Self {
        Self {
            tracks: SlotMap::with_key(),
        }
    }

    /// # Safety
    /// This assumes you've already ensured that the track being added
    /// doesn't have the same name as a track already contained.
    #[inline]
    pub unsafe fn add_track_unchecked(&mut self, track: Track) -> TrackKey {
        self.tracks.insert(track)
    }

    /// Note: this is an O(n) operation,
    /// for faster adding where you know then track name is
    /// unique, use `add_track_unchecked` instead
    pub fn add_track(&mut self, track: Track) -> TrackKey {
        if self.tracks.iter().any(|t| t.1.name == track.name) {
            // If the track already exists, we can just return it
            // This avoids unnecessary duplication of tracks
            panic!("Track with name '{}' already exists.", track.name);
        }

        // # Safety
        // previous iter made sure name is not already present.
        // we do this instead of a second self.tracks.insert in case any other stuff needs to
        // be added for any reason and someone forgets to update this function.
        unsafe { self.add_track_unchecked(track) }
    }

    pub fn get_track(&self, index: TrackKey) -> Option<&Track> {
        self.tracks.get(index)
    }
    pub fn get_track_mut(&mut self, index: TrackKey) -> Option<&mut Track> {
        self.tracks.get_mut(index)
    }

    /// Note: this is an O(n) operation
    pub fn get_track_key(&mut self, name: &str) -> Option<TrackKey> {
        self.tracks
            .iter_mut()
            .find(|t| t.1.name == name)
            .map(|t| t.0)
    }

    /// Note: this is an O(n) operation.
    pub fn get_track_by_name(&self, name: &str) -> Option<&Track> {
        self.tracks.iter().find(|t| t.1.name == name).map(|t| t.1)
    }

    pub fn len(&self) -> usize {
        self.tracks.len()
    }

    pub fn is_empty(&self) -> bool {
        self.tracks.is_empty()
    }
}
