//! The sound side of the application: the short sounds fetched through the generated client and registered with the
//! audio engine under the names the pages' cues use, and the music track streamed from the backend's
//! `[WireFile(CanSeek = true)]` action through the audio crate's request protocol (the generated `track_range` and
//! `track_stream_from` functions answer its requests).

use codebrix_audio::browser::{spawn_local, AudioEngine, OggStream, SoundOptions, StreamFile, StreamOptions, StreamRequest};
use codebrix_audio::playback::SoundLoop;
use codebrix_audio::seek::ByteRange as AudioRange;
use codebrix_audio::spatial::SpatialOptions;
use codebrix_audio::track::TrackStart;
use codebrix_webplatform::api::client::ByteRange;

use crate::generated::api::{effects, tracks};
use crate::web;

/// The ball's sound when it hits the floor.
pub const HIT: &str = "hit";
/// The sound of a shape appearing on the beat grid.
pub const CHIME: &str = "chime";
/// A short click (the self-test's cue sound).
pub const TICK: &str = "tick";
/// The moving source's sound (a seamless loop, mono, positioned).
pub const HUM: &str = "hum";
/// The stream's name (also the analysis source of the music alone).
pub const MUSIC: &str = "music";
/// The group the effects play in.
pub const EFFECTS_GROUP: &str = "effects";

/// Fetches the short sounds from the backend (the generated `effect_bytes`) and registers each with the engine under
/// its name. Ok with how many were loaded; Err with what failed.
pub async fn load_effects(engine: &AudioEngine) -> Result<usize, String> {
    let sounds: [(&str, &str, SoundOptions); 4] = [
        (HIT, "hit.flac", SoundOptions::in_group(EFFECTS_GROUP)),
        (CHIME, "chime.flac", SoundOptions { volume: 0.6, ..SoundOptions::in_group(EFFECTS_GROUP) }),
        (TICK, "tick.flac", SoundOptions::in_group(EFFECTS_GROUP)),
        (HUM, "hum.flac", SoundOptions { looping: SoundLoop::Whole, spatial: Some(SpatialOptions::default()), ..SoundOptions::in_group(EFFECTS_GROUP) }),
    ];
    let mut loaded = 0;
    for (name, file, options) in sounds {
        if engine.sound_info(name).is_some() {
            loaded += 1;
            continue;
        }
        let bytes = effects::effect_bytes(file).await.map_err(|e| format!("{file}: {}", e.message()))?;
        engine.load_sound(name, &bytes, options).await.map_err(|e| format!("{file}: {e}"))?;
        loaded += 1;
    }
    Ok(loaded)
}

/// Opens the music track as a stream placed on the timeline so that the track's time IS the timeline's time (it
/// begins at timeline 0; opened later, or started by the first click after the timeline ran on frame time, it joins
/// in position), moving with every seek of the timeline (back into the track after a seek past its end too), and
/// starts its request loop.
pub fn open_music(engine: &AudioEngine) -> Result<OggStream, String> {
    open_on_timeline(engine, MUSIC, 0.8)
}

/// Opens the music track as a stream named `name` at `volume`, placed on the timeline (its track time is the
/// timeline's time) and following the timeline's seeks, and starts its request loop.
pub fn open_on_timeline(engine: &AudioEngine, name: &str, volume: f32) -> Result<OggStream, String> {
    let options = StreamOptions { start: TrackStart::At(0.0), volume, ..StreamOptions::in_group(MUSIC) };
    let stream = engine.open_stream(name, StreamFile::Seekable { size: None }, options).map_err(|e| e.to_string())?;
    spawn_local(serve(stream.clone(), "music.ogg".to_string()));
    Ok(stream)
}

/// The crate's byte range as the platform client's (the same three shapes).
fn client_range(range: AudioRange) -> ByteRange {
    match range {
        AudioRange::From { start } => ByteRange::From { start },
        AudioRange::Span { start, length } => ByteRange::Span { start, length },
        AudioRange::Last { length } => ByteRange::Last { length },
    }
}

/// The request loop of a stream: every request it makes is answered from the backend's track action until the stream
/// is stopped or closed (a stream that has played to its end keeps waiting: a seek back asks for more). Each download
/// runs in a task of its own.
async fn serve(stream: OggStream, file: String) {
    while let Some(requests) = stream.next_requests().await {
        for request in requests {
            match request {
                StreamRequest::FetchRange { id, range } => match tracks::track_range(&file, client_range(range)).await {
                    Ok(part) => stream.provide_range(id, part.start, &part.bytes, part.total_size, part.etag.as_deref()),
                    Err(error) => stream.range_failed(id, &error.message()),
                },
                StreamRequest::StreamFrom { id, offset } => {
                    let (stream, file) = (stream.clone(), file.clone());
                    spawn_local(async move {
                        match tracks::track_stream_from(&file, offset).await {
                            // The answer's entity tag first: a file replaced on the server since the stream's earlier
                            // answers is noticed (false: this download is not wanted).
                            Ok(mut body) if stream.stream_answered(id, body.etag()) => {
                                if let Err(error) = stream.pump(id, async || body.next().await).await {
                                    web::console_log(&format!("a download of {file} broke off: {}", error.message()));
                                }
                            }
                            Ok(_) => {}
                            Err(error) => {
                                web::console_log(&format!("a download of {file} failed: {}", error.message()));
                                stream.end_of_bytes(id);
                            }
                        }
                    });
                }
                // The pump sees that the download is no longer wanted and stops by itself.
                StreamRequest::Cancel { .. } => {}
            }
        }
    }
}
