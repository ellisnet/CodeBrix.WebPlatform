//! Talking to the backend's REST API: [`client`] holds the transport rules (headers, session
//! refresh and retry, error parsing, files read whole, in pieces or in parts) and [`error`] the
//! error every call returns.

pub mod client;
pub mod error;

pub use client::{Auth, ByteRange, ByteStream, ClientConfig, FilePart, Method, RefreshOutcome, REQUEST_MARKER_HEADER};
pub use error::ApiError;

/// What every generated API function returns.
pub type ApiResult<T> = Result<T, ApiError>;
