//! The one HTTP client. Every request a platform frontend makes goes through here:
//!
//! - absolute URLs built from `window.location.origin` (same origin, so the browser sends the
//!   HttpOnly session cookies by itself); outside a browser, where pages are prerendered, from the
//!   address in an environment variable ([`crate::prerender::backend`]);
//! - the `X-Requested-With` header (the backend's request marker) on every request that changes
//!   state (anything but GET/HEAD);
//! - on 401 from a route that needs sign-in: one refresh call (shared by every request that is
//!   waiting on it) and one retry; when the server refuses the refresh (a 4xx other than 408 and
//!   429), or the retry is 401 too, the application is told the session ended; when the refresh
//!   request gets no answer (or cannot be sent), or the server cannot deal with it now (a 5xx,
//!   such as 503 while the site is offline for maintenance, a 408 timeout or a 429 rate limit),
//!   the request fails with that error and the session is left alone, so the user can simply try
//!   again;
//! - a success answer read as JSON ([`send_json`]), as nothing ([`send_empty`]) or as the bytes
//!   it is ([`send_bytes`], for a file the frontend reads itself); a non-success answer parsed
//!   into [`ApiError`] whichever was asked, because an error is always the standard JSON problem
//!   body;
//! - a file read in pieces as they arrive ([`send_stream`], a [`ByteStream`]), part of a file
//!   ([`send_range`], a [`FilePart`]) and a file read in pieces from an offset on
//!   ([`send_stream_from`]) - the last two through HTTP range requests, which a backend action
//!   answers when it is marked `[WireFile(CanSeek = true)]`. The status, the session refresh and
//!   retry and an error answer are all settled before a stream is handed over, so a
//!   [`ByteStream`] only ever delivers the body of a success;
//! - the browser's HTTP cache: a file read with GET or HEAD through [`send_bytes`] or
//!   [`send_stream`] may be stored and is revalidated with the server on every call (fetch cache
//!   mode "no-cache"), so the backend's `Cache-Control` and `ETag` decide whether it is
//!   downloaded again; a ranged request, and every other request, is never stored ("no-store");
//! - a note of the state-changing requests in flight (any of them may set or clear the session
//!   cookies), which the SignalR client waits for before it negotiates a hub connection;
//! - on a page that is prerendered, only what the machine that draws it can ask as every visitor
//!   would is asked before the application is attached: a request that needs sign-in, or changes
//!   state, waits for the attach, and so is never sent from that machine. What that machine was
//!   answered comes with the page, so until the application is attached the page answers those
//!   requests, and none is sent ([`crate::prerender`]).
//!
//! What only the application knows - the header value its backend expects, where the refresh call
//! goes, and what to do when a session is refreshed or ends - arrives through the crate's one
//! set-up call, [`crate::configure`] (which the generated `configure_platform` makes); it lands
//! here as a [`ClientConfig`].

use std::cell::{Cell, RefCell};
use std::collections::VecDeque;
use std::fmt;
use std::future::Future;
use std::pin::Pin;
use std::rc::Rc;
use std::task::{Context, Poll, Waker};

use dioxus::dioxus_core::spawn_forever;
use futures_core::Stream;
use serde::de::DeserializeOwned;
use serde::Serialize;

use crate::api::error::ApiError;
use crate::prerender::{self, InFlight};

pub use reqwest::Method;

/// Whether a 401 from a route means "session expired" (refresh and retry) or is a real answer
/// (sign-in with a wrong password, or a route anyone may call).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
pub enum Auth {
    /// The route needs a signed-in user.
    Session,
    /// The route may be called without signing in.
    Public,
}

/// The header the backend's request marker travels in.
pub const REQUEST_MARKER_HEADER: &str = "X-Requested-With";

/// What the application tells the client about itself (through [`crate::configure`]).
#[derive(Clone, Default)]
pub struct ClientConfig {
    /// The value of `X-Requested-With` on state-changing requests; the backend refuses such a
    /// request without it. `None` sends no such header.
    pub requested_with: Option<String>,
    /// The path a POST refreshes the session at, e.g. `/api/auth/refresh`. `None`: there is no
    /// refresh, and a 401 from a route that needs sign-in means the session has ended.
    pub refresh_path: Option<String>,
    /// Called with the body of a successful refresh answer (for example to update the stored user).
    pub on_refreshed: Option<Rc<dyn Fn(&str)>>,
    /// Called when the server refuses the refresh (a 4xx other than 408 and 429), or a request is
    /// still 401 after one refresh: the session is gone. Never called when the refresh request got
    /// no answer or the server could not deal with it now (a 5xx, 408 or 429).
    pub on_session_ended: Option<Rc<dyn Fn()>>,
}

/// How an answer's body is read: what [`send_once`] chooses the cache mode by, and how
/// [`OpenResponse::read`] reads a whole body.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum BodyKind {
    /// As text: JSON, or nothing the caller reads.
    Text,
    /// As the bytes it is: a file (read whole, in pieces, or in part).
    Bytes,
}

/// An answer's body, read the way its [`BodyKind`] asked.
#[derive(Debug, PartialEq)]
enum RawBody {
    Text(String),
    Bytes(Vec<u8>),
}

impl RawBody {
    /// The body as text; bytes that are not UTF-8 are replaced, as when an answer is read as text.
    fn into_text(self) -> String {
        match self {
            RawBody::Text(text) => text,
            RawBody::Bytes(bytes) => String::from_utf8_lossy(&bytes).into_owned(),
        }
    }

    /// The body as bytes.
    fn into_bytes(self) -> Vec<u8> {
        match self {
            RawBody::Text(text) => text.into_bytes(),
            RawBody::Bytes(bytes) => bytes,
        }
    }
}

/// An answer read whole: its status and its body.
struct RawResponse {
    status: u16,
    body: RawBody,
}

/// What the client reads of an answer before its body: the status, and the headers a file
/// download needs.
#[derive(Clone, Debug, Default, PartialEq)]
struct ResponseHead {
    status: u16,
    /// `Content-Range`: which bytes of the file a ranged answer carries, and of how many.
    content_range: Option<String>,
    /// `Content-Length`, when it is a number.
    content_length: Option<u64>,
    /// `Content-Encoding`: when the body is encoded (compressed), `Content-Length` counts the
    /// encoded bytes, not the file's.
    content_encoding: Option<String>,
    /// `ETag`, verbatim (quotes and any `W/` included).
    etag: Option<String>,
}

impl ResponseHead {
    /// The head of a transport answer.
    fn of(response: &reqwest::Response) -> ResponseHead {
        let header = |name: &str| {
            response
                .headers()
                .get(name)
                .and_then(|value| value.to_str().ok())
                .map(str::to_string)
        };
        ResponseHead {
            status: response.status().as_u16(),
            content_range: header("content-range"),
            content_length: header("content-length").and_then(|value| value.trim().parse().ok()),
            content_encoding: header("content-encoding"),
            etag: header("etag"),
        }
    }

    fn is_success(&self) -> bool {
        (200..300).contains(&self.status)
    }

    /// The size of the whole file a full (not ranged) answer carries, when the server said it:
    /// its `Content-Length`, unless the body is encoded (then that counts the compressed bytes,
    /// and the file's size is unknown until the body has arrived).
    fn whole_size(&self) -> Option<u64> {
        match self.content_encoding.as_deref().map(str::trim) {
            None | Some("") => self.content_length,
            Some(coding) if coding.eq_ignore_ascii_case("identity") => self.content_length,
            Some(_) => None,
        }
    }
}

/// The body of an answer whose head has arrived; nothing of it has been read yet. Dropping it
/// unread stops the download.
enum OpenBody {
    /// The transport's answer.
    Response(reqwest::Response),
    /// A stand-in body, already in pieces (the crate's tests).
    #[cfg(test)]
    StandIn(VecDeque<Result<Vec<u8>, ApiError>>),
}

impl OpenBody {
    /// Reads the whole body as `kind` asks.
    async fn read(self, kind: BodyKind) -> Result<RawBody, ApiError> {
        match self {
            OpenBody::Response(response) => Ok(match kind {
                BodyKind::Text => RawBody::Text(response.text().await.map_err(|error| ApiError::from_transport(&error))?),
                BodyKind::Bytes => RawBody::Bytes(response.bytes().await.map_err(|error| ApiError::from_transport(&error))?.into()),
            }),
            #[cfg(test)]
            OpenBody::StandIn(pieces) => {
                let mut bytes = Vec::new();
                for piece in pieces {
                    bytes.extend(piece?);
                }
                Ok(match kind {
                    BodyKind::Text => RawBody::Text(String::from_utf8_lossy(&bytes).into_owned()),
                    BodyKind::Bytes => RawBody::Bytes(bytes),
                })
            }
        }
    }

    /// The body as the pieces in which it arrives.
    fn into_pieces(self) -> Pieces {
        match self {
            OpenBody::Response(response) => Box::pin(TransportPieces(Box::pin(response.bytes_stream()))),
            #[cfg(test)]
            OpenBody::StandIn(pieces) => Box::pin(GivenPieces(pieces)),
        }
    }
}

/// An answer whose head has arrived and whose body has not been read yet.
struct OpenResponse {
    head: ResponseHead,
    body: OpenBody,
}

impl OpenResponse {
    /// Reads the whole answer, its body as `kind` asks.
    async fn read(self, kind: BodyKind) -> Result<RawResponse, ApiError> {
        let status = self.head.status;
        Ok(RawResponse { status, body: self.body.read(kind).await? })
    }
}

/// A body in pieces, each failure of the transport an [`ApiError`].
type Pieces = Pin<Box<dyn Stream<Item = Result<Vec<u8>, ApiError>>>>;

/// The pieces of a transport answer's body as reqwest delivers them, its failures (the
/// connection lost while the body arrives) turned into [`ApiError::Network`].
struct TransportPieces<S>(Pin<Box<S>>);

impl<S, B> Stream for TransportPieces<S>
where
    S: Stream<Item = Result<B, reqwest::Error>>,
    B: Into<Vec<u8>>,
{
    type Item = Result<Vec<u8>, ApiError>;

    fn poll_next(mut self: Pin<&mut Self>, cx: &mut Context<'_>) -> Poll<Option<Self::Item>> {
        self.0.as_mut().poll_next(cx).map(|piece| {
            piece.map(|piece| piece.map(Into::into).map_err(|error| ApiError::from_transport(&error)))
        })
    }
}

/// Pieces that are all at hand ([`ByteStream::from_pieces`], and the tests' stand-in bodies).
struct GivenPieces(VecDeque<Result<Vec<u8>, ApiError>>);

impl Stream for GivenPieces {
    type Item = Result<Vec<u8>, ApiError>;

    fn poll_next(mut self: Pin<&mut Self>, _cx: &mut Context<'_>) -> Poll<Option<Self::Item>> {
        Poll::Ready(self.0.pop_front())
    }
}

thread_local! {
    static CLIENT: reqwest::Client = transport();
    static CONFIG: RefCell<ClientConfig> = RefCell::new(ClientConfig::default());
    static REFRESH: RefCell<Option<Rc<RefreshSlot>>> = const { RefCell::new(None) };
}

#[cfg(target_arch = "wasm32")]
fn transport() -> reqwest::Client {
    reqwest::Client::new()
}

/// Outside a browser the backend is one the caller has started, as a rule on the same machine: it
/// is asked directly, whatever proxy the machine's environment names for the network.
#[cfg(not(target_arch = "wasm32"))]
fn transport() -> reqwest::Client {
    reqwest::Client::builder().no_proxy().build().unwrap_or_default()
}

/// Sets the application's values for the REST client alone. An application calls
/// [`crate::configure`] instead, which sets up the SignalR client with the same values.
pub fn configure(config: ClientConfig) {
    CONFIG.with(|cell| *cell.borrow_mut() = config);
}

pub(crate) fn config() -> ClientConfig {
    CONFIG.with(|cell| cell.borrow().clone())
}

fn changes_state(method: &Method) -> bool {
    *method != Method::GET && *method != Method::HEAD
}

/// What the browser's HTTP cache may do with a request (the fetch `cache` mode).
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
enum CacheMode {
    /// "no-store": the browser neither uses a stored answer nor stores this one.
    NoStore,
    /// "no-cache": the browser may store the answer, as the server's `Cache-Control` allows,
    /// but asks the server every time, sending the stored copy's `ETag` along, and uses the
    /// copy only when the server answers 304 Not Modified.
    NoCache,
}

/// The cache mode of a request: "no-cache" for a file read as bytes with GET or HEAD (the
/// generated `_bytes` functions, through [`send_bytes`]), so that an unchanged file is not
/// downloaded again; "no-store" for everything else - every JSON and empty answer, the session
/// refresh, and any request that changes state.
fn cache_mode(method: &Method, read: BodyKind) -> CacheMode {
    if read == BodyKind::Bytes && !changes_state(method) {
        CacheMode::NoCache
    } else {
        CacheMode::NoStore
    }
}

/// Sets the browser's fetch options on a request: the session cookies of the same origin, and
/// the cache mode.
#[cfg(target_arch = "wasm32")]
fn with_browser_options(request: reqwest::RequestBuilder, cache: CacheMode) -> reqwest::RequestBuilder {
    let request = request.fetch_credentials_same_origin();
    match cache {
        CacheMode::NoStore => request.fetch_cache_no_store(),
        CacheMode::NoCache => request.fetch_cache_no_cache(),
    }
}

/// On the host (the crate's tests) there is no browser and nothing to set.
#[cfg(not(target_arch = "wasm32"))]
fn with_browser_options(request: reqwest::RequestBuilder, _cache: CacheMode) -> reqwest::RequestBuilder {
    request
}

/// The cache mode of a request as it is sent: a RANGED request (one with a `Range` header) is
/// never stored ("no-store"): what browsers do with stored partial answers differs, and a part
/// must come from the server, with the ETag the file has now. Any other request as
/// [`cache_mode`] says.
fn request_cache_mode(method: &Method, read: BodyKind, ranged: bool) -> CacheMode {
    if ranged {
        CacheMode::NoStore
    } else {
        cache_mode(method, read)
    }
}

/// Sends one request and returns the answer as soon as its head has arrived, its body not read
/// yet. `range` is the value of a `Range` header to send (a ranged request), or `None`. The
/// cache mode follows from the method, `read` and `range` ([`request_cache_mode`]). A request
/// that cannot be built (an address that is not a valid URL, a header value that is not allowed)
/// fails with [`ApiError::NotSent`] and is never sent; a request that is sent and gets no answer
/// fails with [`ApiError::Network`]. Both carry reqwest's description of the failure.
async fn send_once(method: &Method, path: &str, body: Option<&str>, read: BodyKind, range: Option<&str>) -> Result<OpenResponse, ApiError> {
    let cache = request_cache_mode(method, read, range.is_some());
    #[cfg(test)]
    {
        if let Some(answer) = stand_in_answer(method, path, range, cache) {
            return answer;
        }
    }
    #[cfg(target_arch = "wasm32")]
    let origin = crate::browser::page_origin();
    #[cfg(not(target_arch = "wasm32"))]
    let origin = prerender::backend::address().map_err(|cause| ApiError::NotSent { cause })?;
    let url = format!("{origin}{path}");
    let mut request = CLIENT
        .with(|client| client.request(method.clone(), url))
        .header("Accept", "application/json");
    if changes_state(method) {
        if let Some(marker) = config().requested_with {
            request = request.header(REQUEST_MARKER_HEADER, marker);
        }
    }
    if let Some(body) = body {
        request = request
            .header("Content-Type", "application/json")
            .body(body.to_string());
    }
    if let Some(range) = range {
        request = request.header("Range", range);
    }
    request = with_browser_options(request, cache);
    let response = {
        // The browser stores the answer's cookies before `send` resolves.
        let _in_flight = changes_state(method).then(StateChangeInFlight::begin);
        request.send().await.map_err(|error| ApiError::from_transport(&error))?
    };
    Ok(OpenResponse { head: ResponseHead::of(&response), body: OpenBody::Response(response) })
}

// ---- Requests that may change the session ----------------------------------------------------

/// The requests that change state - and so may set or clear the session cookies: sign-in,
/// sign-out, a refresh - in flight now, and how many have finished. The SignalR client reads
/// this: the server binds a hub connection token to the user who negotiated it and refuses the
/// socket when the browser opens it as someone else (or as nobody), so a hub must not use a token
/// across a change of cookies.
#[derive(Default)]
struct StateChanges {
    in_flight: Cell<usize>,
    finished: Cell<u64>,
    waiters: RefCell<Vec<Waker>>,
}

thread_local! {
    static STATE_CHANGES: StateChanges = StateChanges::default();
}

/// One state-changing request in flight, from when it is sent until it is dropped (answered,
/// failed or cancelled).
pub(crate) struct StateChangeInFlight(());

impl StateChangeInFlight {
    pub(crate) fn begin() -> StateChangeInFlight {
        let _ = STATE_CHANGES.try_with(|changes| changes.in_flight.set(changes.in_flight.get() + 1));
        StateChangeInFlight(())
    }
}

impl Drop for StateChangeInFlight {
    fn drop(&mut self) {
        let _ = STATE_CHANGES.try_with(|changes| {
            changes.in_flight.set(changes.in_flight.get().saturating_sub(1));
            changes.finished.set(changes.finished.get() + 1);
            let waiters: Vec<Waker> = changes.waiters.borrow_mut().drain(..).collect();
            for waker in waiters {
                waker.wake();
            }
        });
    }
}

/// Ready, with how many state-changing requests have finished, when none is in flight; otherwise
/// the task is woken when one finishes.
pub(crate) fn poll_session_settled(cx: &Context<'_>) -> Poll<u64> {
    STATE_CHANGES
        .try_with(|changes| {
            if changes.in_flight.get() == 0 {
                return Poll::Ready(changes.finished.get());
            }
            let mut waiters = changes.waiters.borrow_mut();
            if !waiters.iter().any(|waker| waker.will_wake(cx.waker())) {
                waiters.push(cx.waker().clone());
            }
            Poll::Pending
        })
        .unwrap_or(Poll::Ready(0))
}

/// Whether no state-changing request has been sent or answered since `poll_session_settled`
/// gave `settled`, so the session cookies are the ones the browser had then.
pub(crate) fn session_unchanged_since(settled: u64) -> bool {
    STATE_CHANGES
        .try_with(|changes| changes.in_flight.get() == 0 && changes.finished.get() == settled)
        .unwrap_or(true)
}

/// How many state-changing requests have finished (the fake hub models the cookies with it).
#[cfg(not(target_arch = "wasm32"))]
pub(crate) fn state_changes_finished() -> u64 {
    STATE_CHANGES.try_with(|changes| changes.finished.get()).unwrap_or(0)
}

/// How a session refresh ended. Every caller waiting on the same refresh gets the same outcome.
#[derive(Clone, Debug, PartialEq)]
pub enum RefreshOutcome {
    /// The server renewed the session (a 2xx answer); the application's `on_refreshed` hook has
    /// been handed the answer.
    Refreshed,
    /// The server looked at the session and said no (a 4xx answer other than 408 and 429), or the
    /// application has no refresh path: the session is gone.
    Refused,
    /// The refresh did not settle whether the session is still good, so it is left alone and the
    /// user may simply try again. The error says why: [`ApiError::Network`] or
    /// [`ApiError::NotSent`] (with its cause) when the refresh request got no answer or could not
    /// be sent; [`ApiError::Problem`] (built from the answer, with its status, code and title)
    /// when the server answered but could not deal with the request now - a 5xx, for example 503
    /// with the code "offline" while the site is down for maintenance ([`ApiError::is_offline`]),
    /// 408 (request timeout) or 429 (rate limited) - or answered with a status that is neither
    /// success nor an error (1xx, 3xx).
    Failed(ApiError),
}

/// The shared state of one refresh in flight: its outcome once known and who is waiting.
#[derive(Default)]
struct RefreshSlot {
    outcome: RefCell<Option<RefreshOutcome>>,
    waiters: RefCell<Vec<Waker>>,
}

impl RefreshSlot {
    fn finish(&self, outcome: RefreshOutcome) {
        *self.outcome.borrow_mut() = Some(outcome);
        for waker in self.waiters.borrow_mut().drain(..) {
            waker.wake();
        }
    }
}

struct WaitForRefresh {
    slot: Rc<RefreshSlot>,
}

impl Future for WaitForRefresh {
    type Output = RefreshOutcome;

    fn poll(self: Pin<&mut Self>, cx: &mut Context<'_>) -> Poll<RefreshOutcome> {
        let outcome = self.slot.outcome.borrow().clone();
        match outcome {
            Some(outcome) => Poll::Ready(outcome),
            None => {
                self.slot.waiters.borrow_mut().push(cx.waker().clone());
                Poll::Pending
            }
        }
    }
}

/// Sends the refresh request once and reads what its answer means.
async fn refresh_once(refresh_path: &str) -> RefreshOutcome {
    let config = config();
    let result = match send_once(&Method::POST, refresh_path, None, BodyKind::Text, None).await {
        Ok(response) => response.read(BodyKind::Text).await,
        Err(error) => Err(error),
    };
    refresh_outcome(result, &config)
}

/// What the refresh request's result means: a 2xx renewed the session (its answer is handed to
/// the application's `on_refreshed` hook); a 4xx refused it, except 408 and 429, which say "not
/// now" rather than "no"; anything else - those two, a 5xx, an unexpected 1xx or 3xx, or no answer
/// at all (a transport error) - leaves the session unknown. Only a definite "no" signs the user
/// out, so every status the client does not understand as one is treated as a failure to refresh.
fn refresh_outcome(result: Result<RawResponse, ApiError>, config: &ClientConfig) -> RefreshOutcome {
    match result {
        Ok(response) if (200..300).contains(&response.status) => {
            if let Some(on_refreshed) = &config.on_refreshed {
                on_refreshed(&response.body.into_text());
            }
            RefreshOutcome::Refreshed
        }
        Ok(response) if refuses_the_session(response.status) => RefreshOutcome::Refused,
        Ok(response) => RefreshOutcome::Failed(ApiError::from_response(response.status, &response.body.into_text())),
        Err(error) => RefreshOutcome::Failed(error),
    }
}

/// Whether a refresh answer with `status` is the server's "no" to the session: a 4xx, except 408
/// (request timeout) and 429 (rate limited), which only say "not now".
fn refuses_the_session(status: u16) -> bool {
    (400..500).contains(&status) && status != 408 && status != 429
}

/// Refreshes the session once, however many callers ask at the same time (a refresh token that
/// rotates would sign the user out if two refreshes ran in parallel); every caller waiting on it
/// gets the same [`RefreshOutcome`]. The refresh itself runs as a root task so it completes even
/// if the component that started it goes away. [`RefreshOutcome::Refused`] at once when the
/// application has no refresh path. Must be called from inside the running application.
///
/// On a page that is prerendered it waits until the application is attached, like every request
/// that changes state.
pub async fn refresh_session() -> RefreshOutcome {
    prerender::wait_until_attached!();
    let Some(refresh_path) = config().refresh_path else {
        return RefreshOutcome::Refused;
    };
    let existing = REFRESH.with(|cell| cell.borrow().clone());
    let slot = match existing {
        Some(slot) => slot,
        None => {
            let slot = Rc::new(RefreshSlot::default());
            REFRESH.with(|cell| *cell.borrow_mut() = Some(slot.clone()));
            let worker = slot.clone();
            spawn_forever(async move {
                let outcome = refresh_once(&refresh_path).await;
                REFRESH.with(|cell| *cell.borrow_mut() = None);
                worker.finish(outcome);
            });
            slot
        }
    };
    WaitForRefresh { slot }.await
}

fn session_ended() {
    if let Some(on_session_ended) = config().on_session_ended {
        on_session_ended();
    }
}

/// What a request that needs sign-in does after its first answer was 401 and the session
/// refresh ended with `outcome`: `Ok` - send it again (the session was renewed); the server
/// refused the refresh - the session is gone: the application is told and the request fails
/// with [`ApiError::Unauthorized`]; the refresh failed (no answer, or a 5xx) - the request fails
/// with the refresh's own error and the session is left alone.
fn after_refresh(outcome: RefreshOutcome) -> Result<(), ApiError> {
    match outcome {
        RefreshOutcome::Refreshed => Ok(()),
        RefreshOutcome::Refused => {
            session_ended();
            Err(ApiError::Unauthorized)
        }
        RefreshOutcome::Failed(error) => Err(error),
    }
}

/// Sends a request with the refresh-and-retry rule and returns its final answer, its body not
/// read yet: a 401 from a route that needs sign-in is answered by one session refresh and one
/// retry; a retry that is 401 again ends the session. Any other answer, success or not, is
/// returned as it is. A 401 that is acted on is first read to its end, as `read` asks, exactly as
/// every answer was before the file functions existed: a failure while its body arrives is the
/// request's [`ApiError::Network`] (no refresh is started, and a retry's 401 does not end the
/// session), and the connection stays fit to be used again.
async fn send_with_retry(
    method: &Method,
    path: &str,
    body: Option<&str>,
    auth: Auth,
    read: BodyKind,
    range: Option<&str>,
) -> Result<OpenResponse, ApiError> {
    let first = send_once(method, path, body, read, range).await?;
    if first.head.status != 401 || auth != Auth::Session {
        return Ok(first);
    }
    first.read(read).await?;
    after_refresh(refresh_session().await)?;
    let second = send_once(method, path, body, read, range).await?;
    if second.head.status == 401 {
        second.read(read).await?;
        session_ended();
        return Err(ApiError::Unauthorized);
    }
    Ok(second)
}

/// Whether a request is the visitor's own: its answer depends on who is signed in, or it changes
/// something. On a page that is prerendered such a request waits until the application is attached,
/// and only then counts as one the page is waiting for: the machine that draws the page ahead of
/// time is nobody, and must change nothing, so there it is never sent.
fn is_the_visitors(method: &Method, auth: Auth) -> bool {
    auth == Auth::Session || changes_state(method)
}

/// Whether a request is one whose answer a prerendered page carries: a public GET that is told from
/// every other by its address alone, and whose answer is read as a text. A file is not: the browser
/// gets it from the backend, as it does a picture.
#[cfg_attr(all(target_arch = "wasm32", not(feature = "prerender")), allow(dead_code))]
fn comes_with_the_page(method: &Method, body: Option<&str>, auth: Auth, read: BodyKind) -> bool {
    *method == Method::GET && body.is_none() && auth == Auth::Public && read == BodyKind::Text
}

/// Runs a request with the refresh-and-retry rule. Returns the body of a 2xx answer, read as
/// `read` asks. While the application is being attached to a prerendered page, the page itself
/// answers what it was drawn from; on the machine that draws it, that is where those answers are
/// kept.
async fn execute(method: Method, path: &str, body: Option<String>, auth: Auth, read: BodyKind) -> Result<RawBody, ApiError> {
    prerender::wait_until_attached!(if is_the_visitors(&method, auth));
    let _in_flight = InFlight::begin(path);
    prerender::answered_by_the_page!(path, if comes_with_the_page(&method, body.as_deref(), auth, read));
    let answer = prerender::noting_failures!(path, {
        let response = send_with_retry(&method, path, body.as_deref(), auth, read, None).await?;
        outcome(response.read(read).await?)
    });
    prerender::keep_for_the_page!(path, &answer, if comes_with_the_page(&method, body.as_deref(), auth, read));
    answer
}

/// Runs a request for a file with the refresh-and-retry rule and settles its answer WITHOUT
/// reading the body of a success: the 2xx answer comes back open, and everything else - an
/// error answer, a lost session, a transport failure - is an [`ApiError`] already.
async fn open(method: &Method, path: &str, body: Option<&str>, auth: Auth) -> Result<OpenResponse, ApiError> {
    prerender::wait_until_attached!(if is_the_visitors(method, auth));
    let _in_flight = InFlight::begin(path);
    settle(send_with_retry(method, path, body, auth, BodyKind::Bytes, None).await?).await
}

/// A 2xx answer as it is, its body unread; any other answer read (as text) into the
/// [`ApiError`] its problem body describes.
async fn settle(response: OpenResponse) -> Result<OpenResponse, ApiError> {
    if response.head.is_success() {
        Ok(response)
    } else {
        Err(failure(response.read(BodyKind::Text).await?))
    }
}

/// What the final answer of a request means: its body for a 2xx, otherwise the [`ApiError`] its
/// problem body describes (read as text however the body was read).
fn outcome(response: RawResponse) -> Result<RawBody, ApiError> {
    if (200..300).contains(&response.status) {
        Ok(response.body)
    } else {
        Err(failure(response))
    }
}

/// The [`ApiError`] a non-success answer's problem body describes.
fn failure(response: RawResponse) -> ApiError {
    ApiError::from_response(response.status, &response.body.into_text())
}

/// Writes a request body as JSON.
pub fn body<B: Serialize>(value: &B) -> Result<String, ApiError> {
    serde_json::to_string(value).map_err(|_| ApiError::Decode)
}

/// Sends a request and reads the JSON answer of a success as `T`.
pub async fn send_json<T: DeserializeOwned>(method: Method, path: &str, body: Option<String>, auth: Auth) -> Result<T, ApiError> {
    let text = execute(method, path, body, auth, BodyKind::Text).await?.into_text();
    prerender::noting_failures!(path, { serde_json::from_str(&text).map_err(|_| ApiError::Decode) })
}

/// Sends a request whose success answer carries nothing the caller reads (a 204, for example).
pub async fn send_empty(method: Method, path: &str, body: Option<String>, auth: Auth) -> Result<(), ApiError> {
    execute(method, path, body, auth, BodyKind::Text).await.map(|_| ())
}

/// Sends a request and returns the body of a success answer as the bytes it is (a file the
/// frontend reads itself, such as model or glyph data). Everything else is as for [`send_json`]:
/// the request marker, the session refresh and retry, the note of a state change in flight, and
/// an error answer (the standard JSON problem body) turned into an [`ApiError`]. The one
/// difference: a GET or HEAD is sent with the fetch cache mode "no-cache", so the browser may keep
/// the answer (as far as its `Cache-Control` allows) and asks the server every time whether it
/// changed - an unchanged file then costs a 304 instead of a download. A backend that answers
/// `Cache-Control: no-store` (as it should for private data) is never stored. Any other method is
/// "no-store", like [`send_json`] and [`send_empty`].
pub async fn send_bytes(method: Method, path: &str, body: Option<String>, auth: Auth) -> Result<Vec<u8>, ApiError> {
    execute(method, path, body, auth, BodyKind::Bytes).await.map(RawBody::into_bytes)
}

// ---- Files in pieces and in parts -------------------------------------------------------------

/// Which bytes of a file to ask for ([`send_range`]). Offsets and lengths are in bytes.
#[derive(Clone, Copy, Debug, PartialEq, Eq, Hash)]
pub enum ByteRange {
    /// From `start` to the end of the file.
    From { start: u64 },
    /// `length` bytes from `start` on (fewer when the file ends first). `length` must not be 0.
    Span { start: u64, length: u64 },
    /// The last `length` bytes of the file (the whole file when it is shorter). `length` must not
    /// be 0.
    Last { length: u64 },
}

impl ByteRange {
    /// The value of the `Range` header that asks for these bytes (`bytes=0-499`, `bytes=500-`,
    /// `bytes=-500`). A range of no bytes cannot be asked for: [`ApiError::NotSent`], and nothing
    /// is sent.
    fn header_value(self) -> Result<String, ApiError> {
        match self {
            ByteRange::Span { length: 0, .. } | ByteRange::Last { length: 0 } => Err(ApiError::NotSent {
                cause: format!("{self:?} asks for no bytes: a byte range must be at least one byte long"),
            }),
            ByteRange::From { start } => Ok(format!("bytes={start}-")),
            ByteRange::Span { start, length } => Ok(format!("bytes={start}-{}", start.saturating_add(length - 1))),
            ByteRange::Last { length } => Ok(format!("bytes=-{length}")),
        }
    }
}

/// Part of a file ([`send_range`]), with where it sits and how big the whole file is.
#[derive(Clone, Debug, Default, PartialEq, Eq)]
pub struct FilePart {
    /// The bytes of the part.
    pub bytes: Vec<u8>,
    /// The offset in the file of the first of them.
    pub start: u64,
    /// The size of the whole file, in bytes.
    pub total_size: u64,
    /// The file's `ETag` as the answer gave it (verbatim), or `None` when the server sent none.
    /// Parts with the same strong ETag (one that does not start with `W/`) come from the same
    /// version of the file; compare it with the first part's to notice a file that changed
    /// between requests.
    pub etag: Option<String>,
}

/// A body arriving in pieces ([`send_stream`], [`send_stream_from`]): read it with
/// [`next`](ByteStream::next) (or as a [`futures_core::Stream`]). It only ever carries the body
/// of a success: the status, the session refresh and an error answer were settled before it was
/// handed over. Not `Send`: it belongs to the browser page's thread, and is read by the task that
/// awaits it. Dropping it before the end stops the download.
///
/// A stream that is KEPT BUT NOT READ keeps its download open, and with it a connection to the
/// server. Over HTTP/1.1 (what a backend serves in development over plain http) a browser opens
/// only a few connections to one origin (six in Chrome and Firefox), and every other request to
/// the backend - JSON calls included - waits until one is free. Drop a stream you stop reading
/// for a while (a paused player that has read ahead) and ask again later from where you stopped
/// ([`send_stream_from`]); do not hold several unread streams open.
pub struct ByteStream {
    pieces: Pieces,
    start: u64,
    total_size: Option<u64>,
    etag: Option<String>,
    ended: bool,
    /// Under way while a piece is waited for.
    awaited: InFlight,
}

impl ByteStream {
    fn new(pieces: Pieces, start: u64, total_size: Option<u64>, etag: Option<String>) -> ByteStream {
        ByteStream { pieces, start, total_size, etag, ended: false, awaited: InFlight::default() }
    }

    /// A stream that delivers `pieces` in order: for tests, and for code that holds the pieces
    /// already. `start` and `total_size` are what [`start`](ByteStream::start) and
    /// [`total_size`](ByteStream::total_size) report; it has no ETag (see
    /// [`with_etag`](ByteStream::with_etag)). As with a download, empty pieces are skipped and an
    /// error ends the stream.
    pub fn from_pieces(
        pieces: impl IntoIterator<Item = Result<Vec<u8>, ApiError>>,
        start: u64,
        total_size: Option<u64>,
    ) -> ByteStream {
        ByteStream::new(Box::pin(GivenPieces(pieces.into_iter().collect())), start, total_size, None)
    }

    /// The same stream, reporting `etag` as its [`etag`](ByteStream::etag).
    pub fn with_etag(mut self, etag: impl Into<String>) -> ByteStream {
        self.etag = Some(etag.into());
        self
    }

    /// The next piece, as soon as it has arrived; `None` at the end. Pieces are never empty. An
    /// error (the connection lost while the body arrives: [`ApiError::Network`]) ends the stream:
    /// after it, `None`.
    pub async fn next(&mut self) -> Option<Result<Vec<u8>, ApiError>> {
        std::future::poll_fn(|cx| Pin::new(&mut *self).poll_next(cx)).await
    }

    /// The offset in the file of the first byte this stream delivers: 0 for [`send_stream`], the
    /// server's start of the part for [`send_stream_from`].
    pub fn start(&self) -> u64 {
        self.start
    }

    /// The size of the whole file when the server said it: from `Content-Range` for
    /// [`send_stream_from`]; from `Content-Length` for [`send_stream`], unless the answer is
    /// compressed (then `None`).
    pub fn total_size(&self) -> Option<u64> {
        self.total_size
    }

    /// The file's `ETag` as the answer gave it (verbatim), or `None` when the server sent none;
    /// known before the first piece is read. See [`FilePart::etag`].
    pub fn etag(&self) -> Option<&str> {
        self.etag.as_deref()
    }
}

impl Stream for ByteStream {
    type Item = Result<Vec<u8>, ApiError>;

    fn poll_next(mut self: Pin<&mut Self>, cx: &mut Context<'_>) -> Poll<Option<Self::Item>> {
        let this = &mut *self;
        loop {
            if this.ended {
                return Poll::Ready(None);
            }
            let polled = this.pieces.as_mut().poll_next(cx);
            this.awaited.set(polled.is_pending());
            let piece = match polled {
                Poll::Pending => return Poll::Pending,
                Poll::Ready(piece) => piece,
            };
            match piece {
                Some(Ok(piece)) if piece.is_empty() => continue,
                Some(Ok(piece)) => return Poll::Ready(Some(Ok(piece))),
                end => {
                    // The end, or an error that ends it: let the download go.
                    if let Some(Err(error)) = &end {
                        prerender::answers::failed("a file that was read in pieces", error);
                    }
                    this.ended = true;
                    this.pieces = Box::pin(GivenPieces(VecDeque::new()));
                    return Poll::Ready(end);
                }
            }
        }
    }
}

impl fmt::Debug for ByteStream {
    fn fmt(&self, f: &mut fmt::Formatter<'_>) -> fmt::Result {
        f.debug_struct("ByteStream")
            .field("start", &self.start)
            .field("total_size", &self.total_size)
            .field("etag", &self.etag)
            .field("ended", &self.ended)
            .finish_non_exhaustive()
    }
}

/// The bytes a ranged answer says it carries: `Content-Range: bytes <first>-<last>/<total>`,
/// the total `*` when the server does not know it.
#[derive(Clone, Copy, Debug, PartialEq, Eq)]
struct ContentRange {
    first: u64,
    last: u64,
    total: Option<u64>,
}

impl ContentRange {
    /// Reads a `Content-Range` header value; `None` when it is not one range of bytes (including
    /// the `bytes */<total>` of a 416 answer), or the range is impossible (ends before it starts,
    /// or beyond the total).
    fn parse(value: &str) -> Option<ContentRange> {
        let (unit, rest) = value.trim().split_once(' ')?;
        if !unit.eq_ignore_ascii_case("bytes") {
            return None;
        }
        let (span, total) = rest.trim_start().split_once('/')?;
        let (first, last) = span.split_once('-')?;
        let first = decimal(first)?;
        let last = decimal(last)?;
        let total = match total.trim() {
            "*" => None,
            total => Some(decimal(total)?),
        };
        if first > last || total.is_some_and(|total| last >= total) {
            return None;
        }
        Some(ContentRange { first, last, total })
    }

    /// How many bytes the range covers.
    fn length(&self) -> u64 {
        (self.last - self.first).saturating_add(1)
    }

    /// Whether these are bytes `asked` names, as a server may answer it: a part that starts where
    /// it was asked to (for [`ByteRange::Last`], that many bytes before the end, or at 0 when the
    /// file is shorter; checked when the total is known) and does not run past what was asked
    /// (a [`ByteRange::Span`] may end earlier, when the file ends first or the server sends less;
    /// a [`ByteRange::Last`] must reach the end).
    fn answers(&self, asked: ByteRange) -> bool {
        match asked {
            ByteRange::From { start } => self.first == start,
            ByteRange::Span { start, length } => {
                self.first == start && self.last <= start.saturating_add(length.saturating_sub(1))
            }
            ByteRange::Last { length } => match self.total {
                Some(total) => self.first == total.saturating_sub(length) && self.last.saturating_add(1) == total,
                None => true,
            },
        }
    }

    /// Whether the part runs to the end of the file (`true` when the total is not known).
    fn reaches_the_end(&self) -> bool {
        self.total.is_none_or(|total| self.last.saturating_add(1) == total)
    }
}

/// The size of the file a 416 answer names (`Content-Range: bytes */<total>`); `None` when the
/// header is not of that form.
fn unsatisfied_total(value: &str) -> Option<u64> {
    let (unit, rest) = value.trim().split_once(' ')?;
    if !unit.eq_ignore_ascii_case("bytes") {
        return None;
    }
    decimal(rest.trim().strip_prefix("*/")?.trim())
}

/// Whether an answer to a ranged request says the file is EMPTY: 416 with `bytes */0`. No range
/// of an empty file can be satisfied, but a range that starts at its beginning asks for what an
/// empty file has - nothing - so [`send_range`] and [`send_stream_from`] answer it with no bytes.
fn is_empty_file(head: &ResponseHead) -> bool {
    head.status == 416 && head.content_range.as_deref().and_then(unsatisfied_total) == Some(0)
}

/// A number written in decimal digits only (no sign, no spaces).
fn decimal(text: &str) -> Option<u64> {
    if text.is_empty() || !text.bytes().all(|byte| byte.is_ascii_digit()) {
        return None;
    }
    text.parse().ok()
}

/// Which bytes of the file the success answer of a ranged request for `asked` carries. It must
/// be 206 Partial Content with a readable `Content-Range` that answers `asked`
/// ([`ContentRange::answers`]); any other success - as a rule 200 with the whole file, from a
/// server or action that does not answer range requests - fails with
/// [`ApiError::range_not_supported`] (its body is never read), and a 206 without a readable
/// `Content-Range`, or with one for other bytes than were asked for, with [`ApiError::Decode`].
fn part_of_file(head: &ResponseHead, asked: ByteRange) -> Result<ContentRange, ApiError> {
    if head.status != 206 {
        return Err(ApiError::range_not_supported(head.status));
    }
    let range = head.content_range.as_deref().and_then(ContentRange::parse).ok_or(ApiError::Decode)?;
    if !range.answers(asked) {
        return Err(ApiError::Decode);
    }
    Ok(range)
}

/// Reads the part a settled ranged answer carries. Besides [`part_of_file`]'s rules: the total
/// size must be known, and the body must be exactly as long as the range it names (except for
/// HEAD, which has none); otherwise [`ApiError::Decode`].
async fn read_part(response: OpenResponse, method: &Method, asked: ByteRange) -> Result<FilePart, ApiError> {
    let range = part_of_file(&response.head, asked)?;
    let total_size = range.total.ok_or(ApiError::Decode)?;
    let etag = response.head.etag.clone();
    let bytes = response.body.read(BodyKind::Bytes).await?.into_bytes();
    if *method != Method::HEAD && bytes.len() as u64 != range.length() {
        return Err(ApiError::Decode);
    }
    Ok(FilePart { bytes, start: range.first, total_size, etag })
}

/// The stream of the part a settled answer to a request for the file from `offset` on carries
/// ([`part_of_file`]'s rules); its total size is `None` when the server wrote `*`. The part must
/// run to the end of the file when the total is known: a server that sends less (some cap the
/// size of a part) would otherwise end the stream early, as if the file ended there - that is
/// [`ApiError::Decode`] instead.
fn stream_part(response: OpenResponse, offset: u64) -> Result<ByteStream, ApiError> {
    let range = part_of_file(&response.head, ByteRange::From { start: offset })?;
    if !range.reaches_the_end() {
        return Err(ApiError::Decode);
    }
    Ok(ByteStream::new(response.body.into_pieces(), range.first, range.total, response.head.etag))
}

/// The stream of the whole body of a settled answer. A 206 Partial Content to a request that
/// asked for no range is not the whole file: [`ApiError::Decode`], its body never read.
fn stream_whole(response: OpenResponse) -> Result<ByteStream, ApiError> {
    if response.head.status == 206 {
        return Err(ApiError::Decode);
    }
    let total_size = response.head.whole_size();
    Ok(ByteStream::new(response.body.into_pieces(), 0, total_size, response.head.etag))
}

/// The settled answer to a ranged request ([`open_ranged`]).
enum RangedAnswer {
    /// A 2xx answer, its body unread.
    Open(OpenResponse),
    /// The file is empty and the range asked for starts at its beginning: no bytes. The answer's
    /// ETag, if it had one.
    EmptyFile(Option<String>),
}

/// Runs a ranged request for `asked` with the refresh-and-retry rule. [`RangedAnswer::EmptyFile`]
/// when the server says the file is empty and `asked` starts at its beginning
/// ([`is_empty_file`]); otherwise as [`open`]: the 2xx answer open, everything else an
/// [`ApiError`]. A range of no bytes is [`ApiError::NotSent`], and nothing is sent.
async fn open_ranged(method: &Method, path: &str, body: Option<&str>, auth: Auth, asked: ByteRange) -> Result<RangedAnswer, ApiError> {
    let header = asked.header_value()?;
    prerender::wait_until_attached!(if is_the_visitors(method, auth));
    let _in_flight = InFlight::begin(path);
    let response = send_with_retry(method, path, body, auth, BodyKind::Bytes, Some(&header)).await?;
    let from_the_beginning = matches!(asked, ByteRange::From { start: 0 } | ByteRange::Span { start: 0, .. } | ByteRange::Last { .. });
    if from_the_beginning && is_empty_file(&response.head) {
        let etag = response.head.etag.clone();
        // Read to its end (a short problem body), so the connection stays fit to be used again;
        // what it says is known already.
        let _ = response.body.read(BodyKind::Bytes).await;
        return Ok(RangedAnswer::EmptyFile(etag));
    }
    settle(response).await.map(RangedAnswer::Open)
}

/// Sends a request and returns the body of a success answer as a [`ByteStream`] - its pieces as
/// they arrive, for a file too large to hold whole or one to start using before it has arrived.
/// Everything else is as for [`send_bytes`] (the cache mode included): the request marker, the
/// session refresh and retry, the note of a state change in flight, and an error answer turned
/// into an [`ApiError`] - all settled before the stream is returned, so an `Ok` stream carries a
/// success's body and nothing else. A failure while the body arrives is the stream's last item.
/// A 206 Partial Content answer (a part, although none was asked for) is [`ApiError::Decode`].
pub async fn send_stream(method: Method, path: &str, body: Option<String>, auth: Auth) -> Result<ByteStream, ApiError> {
    prerender::noting_failures!(path, {
        let response = open(&method, path, body.as_deref(), auth).await?;
        stream_whole(response)
    })
}

/// Sends a ranged request (HTTP `Range`) for the bytes `range` names and returns them as a
/// [`FilePart`], with where they sit in the file, the size of the whole file (from the answer's
/// `Content-Range`) and the file's ETag. The backend action must answer range requests (marked
/// `[WireFile(CanSeek = true)]`). Errors, the session refresh and retry, and the request marker
/// are as for [`send_bytes`]; the differences: the request is never stored in, or answered from,
/// the browser's HTTP cache ("no-store"), and -
///   - a success that is not 206 Partial Content (as a rule 200 with the whole file: the server or
///     action does not answer range requests) fails with an [`ApiError::Problem`] whose code is
///     "range_not_supported" ([`ApiError::is_range_not_supported`]), without reading the file;
///   - a range that begins at or beyond the end of the file is the server's 416 answer, an
///     ordinary [`ApiError::Problem`] ([`ApiError::is_range_not_satisfiable`]) - except that a
///     range that starts at the beginning of an EMPTY file (the 416 says `bytes */0`):
///     `From { start: 0 }`, `Span { start: 0, .. }` or any `Last` gives a part of no bytes, with
///     `start` and `total_size` 0;
///   - a [`ByteRange`] of no bytes is [`ApiError::NotSent`], and nothing is sent;
///   - a 206 without a readable `Content-Range`, without the total size, with a body of another
///     length than it names, or for other bytes than were asked for (a part that starts
///     elsewhere, runs past a `Span`, or - for `Last` - does not end at the end of the file) is
///     [`ApiError::Decode`]. A part may be SHORTER than a `Span` or `From` asked for (the file
///     ends first, or the server sends less): `start + bytes.len()` is where it ends.
pub async fn send_range(method: Method, path: &str, body: Option<String>, auth: Auth, range: ByteRange) -> Result<FilePart, ApiError> {
    prerender::noting_failures!(path, {
        match open_ranged(&method, path, body.as_deref(), auth, range).await? {
            RangedAnswer::Open(response) => read_part(response, &method, range).await,
            RangedAnswer::EmptyFile(etag) => Ok(FilePart { bytes: Vec::new(), start: 0, total_size: 0, etag }),
        }
    })
}

/// Sends a ranged request for the file from byte `offset` to its end and returns the body as a
/// [`ByteStream`] whose [`start`](ByteStream::start) is that offset and whose
/// [`total_size`](ByteStream::total_size) is the whole file's size (from `Content-Range`). As
/// [`send_range`] in everything else: "no-store", "range_not_supported" for an answer that is not
/// 206, the server's 416 for an offset at or beyond the end (offset 0 of an EMPTY file: a stream
/// of no pieces whose total size is 0), and everything settled before the stream is returned. A
/// 206 that does not start at `offset`, or - when the total size is known - does not run to the
/// end of the file (a server that caps the size of a part), is [`ApiError::Decode`], so a stream
/// never ends early as if the file ended there.
pub async fn send_stream_from(method: Method, path: &str, body: Option<String>, auth: Auth, offset: u64) -> Result<ByteStream, ApiError> {
    prerender::noting_failures!(path, {
        match open_ranged(&method, path, body.as_deref(), auth, ByteRange::From { start: offset }).await? {
            RangedAnswer::Open(response) => stream_part(response, offset),
            RangedAnswer::EmptyFile(etag) => Ok(ByteStream::new(Box::pin(GivenPieces(VecDeque::new())), 0, Some(0), etag)),
        }
    })
}

// ---- A stand-in server (the crate's tests) ---------------------------------------------------

/// A request as the stand-in server saw it.
#[cfg(test)]
#[derive(Clone, Debug, PartialEq)]
struct SentRequest {
    method: Method,
    path: String,
    range: Option<String>,
    cache: CacheMode,
}

/// The answers a test has queued, and the requests that took them.
#[cfg(test)]
#[derive(Default)]
struct StandInServer {
    answers: VecDeque<Result<OpenResponse, ApiError>>,
    sent: Vec<SentRequest>,
}

#[cfg(test)]
thread_local! {
    static STAND_IN: RefCell<Option<StandInServer>> = const { RefCell::new(None) };
}

/// The stand-in server's next answer, when a test installed one; `None` sends for real.
#[cfg(test)]
fn stand_in_answer(method: &Method, path: &str, range: Option<&str>, cache: CacheMode) -> Option<Result<OpenResponse, ApiError>> {
    STAND_IN.with(|cell| {
        let mut cell = cell.borrow_mut();
        let server = cell.as_mut()?;
        server.sent.push(SentRequest {
            method: method.clone(),
            path: path.to_string(),
            range: range.map(str::to_string),
            cache,
        });
        Some(server.answers.pop_front().unwrap_or_else(|| {
            Err(ApiError::Network { cause: "the stand-in server has no answer left".to_string() })
        }))
    })
}

/// Puts the client's settings back (tests share threads when run with one test thread).
#[cfg(test)]
pub(crate) fn reset_for_tests() {
    CONFIG.with(|cell| *cell.borrow_mut() = ClientConfig::default());
    STAND_IN.with(|cell| *cell.borrow_mut() = None);
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn only_get_and_head_leave_state_alone() {
        assert!(!changes_state(&Method::GET));
        assert!(!changes_state(&Method::HEAD));
        assert!(changes_state(&Method::POST));
        assert!(changes_state(&Method::PUT));
        assert!(changes_state(&Method::DELETE));
    }

    #[test]
    fn a_file_read_with_get_or_head_is_revalidated_not_refused_by_the_cache() {
        assert_eq!(cache_mode(&Method::GET, BodyKind::Bytes), CacheMode::NoCache);
        assert_eq!(cache_mode(&Method::HEAD, BodyKind::Bytes), CacheMode::NoCache);
    }

    #[test]
    fn a_file_read_with_a_state_changing_method_is_never_stored() {
        assert_eq!(cache_mode(&Method::POST, BodyKind::Bytes), CacheMode::NoStore);
        assert_eq!(cache_mode(&Method::PUT, BodyKind::Bytes), CacheMode::NoStore);
        assert_eq!(cache_mode(&Method::PATCH, BodyKind::Bytes), CacheMode::NoStore);
        assert_eq!(cache_mode(&Method::DELETE, BodyKind::Bytes), CacheMode::NoStore);
    }

    #[test]
    fn json_and_empty_answers_are_never_stored_whatever_the_method() {
        for method in [Method::GET, Method::HEAD, Method::POST, Method::PUT, Method::PATCH, Method::DELETE] {
            assert_eq!(cache_mode(&method, BodyKind::Text), CacheMode::NoStore, "{method}");
        }
    }

    #[test]
    fn configure_replaces_the_defaults() {
        let _reset = Reset;
        reset_for_tests();
        assert_eq!(config().refresh_path, None);
        assert_eq!(config().requested_with, None);
        configure(ClientConfig {
            requested_with: Some("Example".to_string()),
            refresh_path: Some("/api/session/refresh".to_string()),
            ..ClientConfig::default()
        });
        assert_eq!(config().requested_with.as_deref(), Some("Example"));
        assert_eq!(config().refresh_path.as_deref(), Some("/api/session/refresh"));
    }

    #[test]
    fn without_a_refresh_path_a_refresh_fails_at_once() {
        let _reset = Reset;
        reset_for_tests();
        // No request is sent and no task is spawned (which would need a Dioxus runtime).
        assert_eq!(crate::signalr::testing::block_on(refresh_session()), RefreshOutcome::Refused);
    }

    struct Reset;

    impl Drop for Reset {
        fn drop(&mut self) {
            reset_for_tests();
        }
    }

    /// Counts the application's `on_session_ended` calls.
    fn count_session_ends() -> Rc<Cell<usize>> {
        let ended = Rc::new(Cell::new(0));
        let counter = ended.clone();
        configure(ClientConfig {
            on_session_ended: Some(Rc::new(move || counter.set(counter.get() + 1))),
            ..ClientConfig::default()
        });
        ended
    }

    #[test]
    fn a_refreshed_session_sends_the_request_again_and_keeps_the_session() {
        let _reset = Reset;
        let ended = count_session_ends();
        assert_eq!(after_refresh(RefreshOutcome::Refreshed), Ok(()));
        assert_eq!(ended.get(), 0);
    }

    #[test]
    fn a_refresh_the_server_refused_ends_the_session() {
        let _reset = Reset;
        let ended = count_session_ends();
        assert_eq!(after_refresh(RefreshOutcome::Refused), Err(ApiError::Unauthorized));
        assert_eq!(ended.get(), 1);
    }

    #[test]
    fn a_refresh_that_got_no_answer_fails_the_request_with_its_error_and_keeps_the_session() {
        let _reset = Reset;
        let ended = count_session_ends();
        let network = ApiError::Network { cause: "error sending request".to_string() };
        assert_eq!(after_refresh(RefreshOutcome::Failed(network.clone())), Err(network));
        let not_sent = ApiError::NotSent { cause: "builder error".to_string() };
        assert_eq!(after_refresh(RefreshOutcome::Failed(not_sent.clone())), Err(not_sent));
        assert_eq!(ended.get(), 0);
    }

    /// A configuration whose `on_refreshed` hook records the answers it is handed.
    fn recording_refreshes() -> (ClientConfig, Rc<RefCell<Vec<String>>>) {
        let seen = Rc::new(RefCell::new(Vec::new()));
        let sink = seen.clone();
        let config = ClientConfig {
            on_refreshed: Some(Rc::new(move |body: &str| sink.borrow_mut().push(body.to_string()))),
            ..ClientConfig::default()
        };
        (config, seen)
    }

    #[test]
    fn a_refresh_answered_with_success_renewed_the_session_and_hands_over_the_answer() {
        let (config, seen) = recording_refreshes();
        let response = RawResponse { status: 200, body: RawBody::Text(r#"{"name":"Ada"}"#.to_string()) };
        assert_eq!(refresh_outcome(Ok(response), &config), RefreshOutcome::Refreshed);
        assert_eq!(*seen.borrow(), vec![r#"{"name":"Ada"}"#.to_string()]);
    }

    #[test]
    fn a_refresh_answered_with_a_client_error_was_refused() {
        let (config, seen) = recording_refreshes();
        for status in [400, 401, 403, 404, 407, 409, 410, 428, 430, 499] {
            let response = RawResponse { status, body: RawBody::Text(String::new()) };
            assert_eq!(refresh_outcome(Ok(response), &config), RefreshOutcome::Refused, "{status}");
        }
        assert!(seen.borrow().is_empty());
    }

    #[test]
    fn a_refresh_answered_with_a_timeout_or_a_rate_limit_failed_with_that_problem() {
        let (config, seen) = recording_refreshes();
        let limited = r#"{"title":"Too many attempts. Wait a moment and try again.","status":429,"code":"rate_limited"}"#;
        let response = RawResponse { status: 429, body: RawBody::Text(limited.to_string()) };
        assert_eq!(refresh_outcome(Ok(response), &config), RefreshOutcome::Failed(ApiError::from_response(429, limited)));
        let response = RawResponse { status: 408, body: RawBody::Text(String::new()) };
        let outcome = refresh_outcome(Ok(response), &config);
        assert_eq!(outcome, RefreshOutcome::Failed(ApiError::from_response(408, "")));
        let RefreshOutcome::Failed(error) = outcome else { unreachable!() };
        assert_eq!(error.status(), Some(408));
        assert!(seen.borrow().is_empty());
    }

    #[test]
    fn a_rate_limited_refresh_fails_the_request_with_its_problem_and_keeps_the_session() {
        let _reset = Reset;
        let ended = count_session_ends();
        for status in [408, 429] {
            let problem = ApiError::from_response(status, "");
            assert_eq!(after_refresh(RefreshOutcome::Failed(problem.clone())), Err(problem), "{status}");
        }
        assert_eq!(ended.get(), 0);
    }

    /// The standard problem body the backend answers with while the site is offline.
    const OFFLINE_BODY: &str = r#"{"title":"The site is offline for maintenance. Try again later.","status":503,"code":"offline"}"#;

    #[test]
    fn a_refresh_answered_with_a_server_error_failed_with_that_problem() {
        let (config, seen) = recording_refreshes();
        let response = RawResponse { status: 503, body: RawBody::Text(OFFLINE_BODY.to_string()) };
        let outcome = refresh_outcome(Ok(response), &config);
        assert_eq!(outcome, RefreshOutcome::Failed(ApiError::from_response(503, OFFLINE_BODY)));
        let RefreshOutcome::Failed(error) = outcome else { unreachable!() };
        assert!(error.is_offline());
        assert_eq!(error.status(), Some(503));
        assert_eq!(error.message(), "The site is offline for maintenance. Try again later.");
        for status in [500, 502, 504, 599] {
            let response = RawResponse { status, body: RawBody::Text(String::new()) };
            let outcome = refresh_outcome(Ok(response), &config);
            assert_eq!(outcome, RefreshOutcome::Failed(ApiError::from_response(status, "")), "{status}");
        }
        assert!(seen.borrow().is_empty());
    }

    #[test]
    fn a_refresh_answered_with_neither_success_nor_an_error_failed() {
        let (config, seen) = recording_refreshes();
        for status in [100, 101, 301, 302, 304, 307] {
            let response = RawResponse { status, body: RawBody::Text(String::new()) };
            let outcome = refresh_outcome(Ok(response), &config);
            assert!(matches!(outcome, RefreshOutcome::Failed(ApiError::Problem { .. })), "{status}: {outcome:?}");
        }
        assert!(seen.borrow().is_empty());
    }

    #[test]
    fn a_refresh_the_server_could_not_deal_with_fails_the_request_with_its_problem_and_keeps_the_session() {
        let _reset = Reset;
        let ended = count_session_ends();
        let offline = ApiError::from_response(503, OFFLINE_BODY);
        assert_eq!(after_refresh(RefreshOutcome::Failed(offline.clone())), Err(offline));
        assert_eq!(ended.get(), 0);
    }

    #[test]
    fn a_refresh_request_that_cannot_be_built_is_unreachable_with_its_cause() {
        let (config, seen) = recording_refreshes();
        // What send_once gives when the page origin could not be read: no base for the address.
        let error = ApiError::from_transport(&reqwest::Client::new().post("/api/session/refresh").build().unwrap_err());
        let outcome = refresh_outcome(Err(error.clone()), &config);
        assert_eq!(outcome, RefreshOutcome::Failed(error));
        let RefreshOutcome::Failed(error) = outcome else { unreachable!() };
        assert!(matches!(error, ApiError::NotSent { .. }), "{error:?}");
        assert!(error.cause().expect("a cause").contains("relative URL without a base"));
        assert!(seen.borrow().is_empty());
    }

    #[test]
    fn every_caller_waiting_on_one_refresh_gets_the_same_outcome() {
        let slot = Rc::new(RefreshSlot::default());
        let mut first = WaitForRefresh { slot: slot.clone() };
        let mut second = WaitForRefresh { slot: slot.clone() };
        let mut cx = Context::from_waker(Waker::noop());
        assert!(Pin::new(&mut first).poll(&mut cx).is_pending());
        assert!(Pin::new(&mut second).poll(&mut cx).is_pending());
        assert_eq!(slot.waiters.borrow().len(), 2);
        let outcome = RefreshOutcome::Failed(ApiError::Network { cause: "connection reset".to_string() });
        slot.finish(outcome.clone());
        assert!(slot.waiters.borrow().is_empty());
        assert_eq!(Pin::new(&mut first).poll(&mut cx), Poll::Ready(outcome.clone()));
        assert_eq!(Pin::new(&mut second).poll(&mut cx), Poll::Ready(outcome.clone()));
        // A caller that comes along after the outcome is known gets it at once.
        let mut late = WaitForRefresh { slot };
        assert_eq!(Pin::new(&mut late).poll(&mut cx), Poll::Ready(outcome));
    }

    #[test]
    fn body_writes_json() {
        assert_eq!(body(&vec![1, 2]).unwrap(), "[1,2]");
    }

    #[test]
    fn a_success_read_as_bytes_keeps_every_byte() {
        let bytes = vec![0x00, 0xff, 0xfe, 0x80, b'{', 0x0a];
        let response = RawResponse { status: 200, body: RawBody::Bytes(bytes.clone()) };
        assert_eq!(outcome(response).unwrap().into_bytes(), bytes);
    }

    #[test]
    fn a_success_read_as_text_is_the_text() {
        let response = RawResponse { status: 201, body: RawBody::Text("[1,2]".to_string()) };
        assert_eq!(outcome(response).unwrap().into_text(), "[1,2]");
    }

    #[test]
    fn a_failure_read_as_bytes_is_the_problem_its_body_describes() {
        let problem = r#"{"title":"That item no longer exists.","status":404,"code":"not_found"}"#;
        let response = RawResponse { status: 404, body: RawBody::Bytes(problem.as_bytes().to_vec()) };
        let error = outcome(response).unwrap_err();
        assert_eq!(error, ApiError::from_response(404, problem));
        assert!(error.is_not_found());
        assert_eq!(error.message(), "That item no longer exists.");
    }

    #[test]
    fn an_empty_401_read_as_bytes_means_the_session_is_gone() {
        let response = RawResponse { status: 401, body: RawBody::Bytes(Vec::new()) };
        assert_eq!(outcome(response).unwrap_err(), ApiError::Unauthorized);
    }

    #[test]
    fn a_failure_whose_body_is_not_text_gets_a_readable_default() {
        let response = RawResponse { status: 500, body: RawBody::Bytes(vec![0xff, 0x00, 0xfe]) };
        let error = outcome(response).unwrap_err();
        assert_eq!(error.code(), "server_error");
        assert_eq!(error.message(), "The server had a problem. Try again in a moment.");
    }

    #[test]
    fn a_body_converts_between_text_and_bytes() {
        assert_eq!(RawBody::Text("ab".to_string()).into_bytes(), b"ab".to_vec());
        assert_eq!(RawBody::Bytes(b"ab".to_vec()).into_text(), "ab");
        assert_eq!(RawBody::Bytes(vec![b'a', 0xff]).into_text(), "a\u{fffd}");
    }

    // ---- Files in pieces and in parts ----------------------------------------------------

    use crate::signalr::testing::block_on;

    /// A stand-in answer: `status`, the headers named (lower case: content-range,
    /// content-length, content-encoding, etag) and a body in `pieces`.
    fn answer(status: u16, headers: &[(&str, &str)], pieces: Vec<Result<Vec<u8>, ApiError>>) -> Result<OpenResponse, ApiError> {
        let header = |name: &str| headers.iter().find(|(key, _)| *key == name).map(|(_, value)| value.to_string());
        let head = ResponseHead {
            status,
            content_range: header("content-range"),
            content_length: header("content-length").and_then(|value| value.parse().ok()),
            content_encoding: header("content-encoding"),
            etag: header("etag"),
        };
        Ok(OpenResponse { head, body: OpenBody::StandIn(pieces.into_iter().collect()) })
    }

    /// One piece of a stand-in body.
    fn piece(bytes: &[u8]) -> Result<Vec<u8>, ApiError> {
        Ok(bytes.to_vec())
    }

    /// Installs a stand-in server with `answers` (in order) for the requests of this thread; it is
    /// removed, and the client's settings put back, when the guard is dropped.
    fn stand_in(answers: Vec<Result<OpenResponse, ApiError>>) -> Reset {
        reset_for_tests();
        STAND_IN.with(|cell| *cell.borrow_mut() = Some(StandInServer { answers: answers.into(), sent: Vec::new() }));
        Reset
    }

    /// The requests the stand-in server has seen.
    fn sent() -> Vec<SentRequest> {
        STAND_IN.with(|cell| cell.borrow().as_ref().map(|server| server.sent.clone()).unwrap_or_default())
    }

    /// Every piece of a stream, to its end.
    fn read_all(stream: &mut ByteStream) -> Vec<Result<Vec<u8>, ApiError>> {
        let mut pieces = Vec::new();
        while let Some(piece) = block_on(stream.next()) {
            pieces.push(piece);
        }
        pieces
    }

    const NOT_FOUND_BODY: &str = r#"{"title":"That item no longer exists.","status":404,"code":"not_found"}"#;

    #[test]
    fn a_byte_range_is_written_as_the_range_header() {
        assert_eq!(ByteRange::From { start: 0 }.header_value().unwrap(), "bytes=0-");
        assert_eq!(ByteRange::From { start: 1000 }.header_value().unwrap(), "bytes=1000-");
        assert_eq!(ByteRange::Span { start: 0, length: 500 }.header_value().unwrap(), "bytes=0-499");
        assert_eq!(ByteRange::Span { start: 100, length: 1 }.header_value().unwrap(), "bytes=100-100");
        assert_eq!(ByteRange::Last { length: 4096 }.header_value().unwrap(), "bytes=-4096");
        // A span that would run past the largest offset ends there.
        assert_eq!(
            ByteRange::Span { start: u64::MAX - 1, length: 10 }.header_value().unwrap(),
            format!("bytes={}-{}", u64::MAX - 1, u64::MAX)
        );
    }

    #[test]
    fn a_byte_range_of_no_bytes_is_not_sent() {
        for range in [ByteRange::Span { start: 10, length: 0 }, ByteRange::Last { length: 0 }] {
            let error = range.header_value().unwrap_err();
            assert!(matches!(error, ApiError::NotSent { .. }), "{error:?}");
            assert!(error.cause().unwrap().contains("at least one byte"), "{error:?}");
        }
        let _reset = stand_in(Vec::new());
        let result = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Last { length: 0 }));
        assert!(matches!(result, Err(ApiError::NotSent { .. })), "{result:?}");
        assert!(sent().is_empty());
    }

    #[test]
    fn a_content_range_is_read_with_its_total() {
        assert_eq!(ContentRange::parse("bytes 0-499/1234"), Some(ContentRange { first: 0, last: 499, total: Some(1234) }));
        assert_eq!(ContentRange::parse("bytes 500-1233/1234"), Some(ContentRange { first: 500, last: 1233, total: Some(1234) }));
        assert_eq!(ContentRange::parse("bytes 0-0/1"), Some(ContentRange { first: 0, last: 0, total: Some(1) }));
        assert_eq!(ContentRange::parse(" Bytes  7-9/* "), Some(ContentRange { first: 7, last: 9, total: None }));
        assert_eq!(ContentRange::parse("bytes 0-499/1234").unwrap().length(), 500);
        assert_eq!(ContentRange::parse("bytes 0-0/1").unwrap().length(), 1);
    }

    #[test]
    fn a_content_range_that_is_not_one_possible_range_of_bytes_is_not_read() {
        for value in [
            "",
            "bytes",
            "bytes */1234",
            "bytes 5-4/10",
            "bytes 0-10/10",
            "items 0-1/2",
            "bytes 0-1",
            "bytes a-1/2",
            "bytes +1-2/3",
            "bytes -1-2/3",
            "bytes 1- 2/3",
            "bytes 0-1/x",
            "bytes 0-99999999999999999999/1",
        ] {
            assert_eq!(ContentRange::parse(value), None, "{value:?}");
        }
    }

    #[test]
    fn a_ranged_request_is_never_stored_whatever_the_method() {
        for method in [Method::GET, Method::HEAD, Method::POST] {
            assert_eq!(request_cache_mode(&method, BodyKind::Bytes, true), CacheMode::NoStore, "{method}");
        }
        assert_eq!(request_cache_mode(&Method::GET, BodyKind::Bytes, false), CacheMode::NoCache);
        assert_eq!(request_cache_mode(&Method::GET, BodyKind::Text, false), CacheMode::NoStore);
    }

    #[test]
    fn send_range_returns_the_part_where_it_sits_the_total_size_and_the_etag() {
        let _reset = stand_in(vec![answer(
            206,
            &[("content-range", "bytes 100-103/1000"), ("etag", "\"v1\"")],
            vec![piece(b"ab"), piece(b"cd")],
        )]);
        let part = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Span { start: 100, length: 4 })).unwrap();
        assert_eq!(part, FilePart { bytes: b"abcd".to_vec(), start: 100, total_size: 1000, etag: Some("\"v1\"".to_string()) });
        assert_eq!(
            sent(),
            vec![SentRequest {
                method: Method::GET,
                path: "/api/files/song".to_string(),
                range: Some("bytes=100-103".to_string()),
                cache: CacheMode::NoStore,
            }]
        );
    }

    #[test]
    fn send_range_for_the_last_bytes_reports_where_the_server_put_them() {
        let _reset = stand_in(vec![answer(206, &[("content-range", "bytes 996-999/1000")], vec![piece(b"tail")])]);
        let part = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Last { length: 4 })).unwrap();
        assert_eq!((part.start, part.total_size, part.etag), (996, 1000, None));
        assert_eq!(part.bytes, b"tail".to_vec());
        assert_eq!(sent()[0].range.as_deref(), Some("bytes=-4"));
    }

    #[test]
    fn a_whole_file_instead_of_a_part_fails_as_range_not_supported() {
        let _reset = stand_in(vec![
            answer(200, &[("content-length", "1000")], vec![Err(ApiError::Network { cause: "the whole file must not be read".to_string() })]),
            answer(200, &[], vec![piece(b"whole file")]),
        ]);
        let error = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::From { start: 10 })).unwrap_err();
        assert!(error.is_range_not_supported(), "{error:?}");
        assert_eq!(error.status(), Some(200));
        let error = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 10)).unwrap_err();
        assert!(error.is_range_not_supported(), "{error:?}");
    }

    #[test]
    fn a_part_without_a_readable_content_range_or_total_cannot_be_read() {
        let _reset = stand_in(vec![
            answer(206, &[], vec![piece(b"ab")]),
            answer(206, &[("content-range", "bytes 0-1/*")], vec![piece(b"ab")]),
            answer(206, &[("content-range", "bytes 0-3/10")], vec![piece(b"ab")]),
            answer(206, &[("content-range", "bytes 0-1/10")], vec![piece(b"abc")]),
        ]);
        for _ in 0..4 {
            let result = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Span { start: 0, length: 2 }));
            assert_eq!(result, Err(ApiError::Decode));
        }
    }

    #[test]
    fn a_stream_from_an_offset_starts_there_and_knows_the_total_size() {
        let _reset = stand_in(vec![
            answer(206, &[("content-range", "bytes 1000-1005/1006"), ("etag", "\"v2\"")], vec![piece(b"abc"), piece(b"def")]),
            answer(206, &[("content-range", "bytes 7-9/*")], vec![piece(b"xyz")]),
        ]);
        let mut stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 1000)).unwrap();
        assert_eq!((stream.start(), stream.total_size(), stream.etag()), (1000, Some(1006), Some("\"v2\"")));
        assert_eq!(read_all(&mut stream), vec![piece(b"abc"), piece(b"def")]);
        assert_eq!(sent()[0].range.as_deref(), Some("bytes=1000-"));
        assert_eq!(sent()[0].cache, CacheMode::NoStore);
        let stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 7)).unwrap();
        assert_eq!((stream.start(), stream.total_size()), (7, None));
        let stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 0));
        assert!(matches!(stream, Err(ApiError::Network { .. })), "{stream:?}");
    }

    #[test]
    fn an_error_answer_is_settled_before_any_stream_is_handed_over() {
        // The body the platform's backend answers a range past the end with.
        let problem_416 = r#"{"title":"The requested range is not in the file.","status":416,"code":"validation_failed"}"#;
        let _reset = stand_in(vec![
            answer(404, &[], vec![piece(&NOT_FOUND_BODY.as_bytes()[..10]), piece(&NOT_FOUND_BODY.as_bytes()[10..])]),
            answer(416, &[("content-range", "bytes */1000")], vec![piece(problem_416.as_bytes())]),
            answer(503, &[], vec![piece(OFFLINE_BODY.as_bytes())]),
        ]);
        let error = block_on(send_stream(Method::GET, "/api/files/song", None, Auth::Public)).unwrap_err();
        assert_eq!(error, ApiError::from_response(404, NOT_FOUND_BODY));
        assert!(error.is_not_found());
        let error = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 1000)).unwrap_err();
        assert_eq!(error.status(), Some(416));
        assert!(error.is_range_not_satisfiable());
        assert_eq!(error.message(), "The requested range is not in the file.");
        let error = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::From { start: 0 })).unwrap_err();
        assert!(error.is_offline());
    }

    #[test]
    fn a_401_whose_body_breaks_off_fails_with_the_network_error_and_starts_no_refresh() {
        // As before the file functions existed: the 401 is read to its end before anything is
        // done about it, so a failure while it arrives is the request's own Network error, and
        // the session is not touched (without a refresh path it would otherwise end at once).
        let lost = ApiError::Network { cause: "connection reset".to_string() };
        let _reset = stand_in(vec![
            answer(401, &[], vec![piece(b"{"), Err(lost.clone())]),
            answer(401, &[], vec![Err(lost.clone())]),
            answer(401, &[], vec![Err(lost.clone())]),
        ]);
        let ended = count_session_ends();
        assert_eq!(block_on(send_bytes(Method::GET, "/api/files/song", None, Auth::Session)), Err(lost.clone()));
        assert_eq!(block_on(send_json::<Vec<i32>>(Method::GET, "/api/items", None, Auth::Session)), Err(lost.clone()));
        let stream = block_on(send_stream(Method::GET, "/api/files/song", None, Auth::Session));
        assert!(matches!(&stream, Err(error) if *error == lost), "{stream:?}");
        assert_eq!(sent().len(), 3);
        assert_eq!(ended.get(), 0);
    }

    #[test]
    fn a_part_for_other_bytes_than_were_asked_for_cannot_be_read() {
        let _reset = stand_in(vec![
            // Starts elsewhere.
            answer(206, &[("content-range", "bytes 0-3/1000")], vec![piece(b"abcd")]),
            answer(206, &[("content-range", "bytes 0-9/1000")], vec![piece(b"0123456789")]),
            // Runs past the span.
            answer(206, &[("content-range", "bytes 100-104/1000")], vec![piece(b"abcde")]),
            // The last bytes, but not at the end.
            answer(206, &[("content-range", "bytes 990-993/1000")], vec![piece(b"abcd")]),
            // From the offset asked for, elsewhere.
            answer(206, &[("content-range", "bytes 0-9/10")], vec![piece(b"0123456789")]),
        ]);
        let span = ByteRange::Span { start: 100, length: 4 };
        assert_eq!(block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, span)), Err(ApiError::Decode));
        let from = ByteRange::From { start: 10 };
        assert_eq!(block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, from)), Err(ApiError::Decode));
        assert_eq!(block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, span)), Err(ApiError::Decode));
        let last = ByteRange::Last { length: 4 };
        assert_eq!(block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, last)), Err(ApiError::Decode));
        let stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 5));
        assert!(matches!(stream, Err(ApiError::Decode)), "{stream:?}");
    }

    #[test]
    fn a_part_shorter_than_asked_for_because_the_file_ends_first_is_read() {
        let _reset = stand_in(vec![
            answer(206, &[("content-range", "bytes 100-101/102")], vec![piece(b"ab")]),
            answer(206, &[("content-range", "bytes 0-2/3")], vec![piece(b"abc")]),
        ]);
        let part = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Span { start: 100, length: 4 })).unwrap();
        assert_eq!((part.start, part.total_size, part.bytes), (100, 102, b"ab".to_vec()));
        let part = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Last { length: 10 })).unwrap();
        assert_eq!((part.start, part.total_size, part.bytes), (0, 3, b"abc".to_vec()));
    }

    #[test]
    fn a_stream_from_an_offset_that_the_server_cuts_short_fails_instead_of_ending_early() {
        let _reset = stand_in(vec![
            answer(206, &[("content-range", "bytes 10-19/1000")], vec![piece(b"0123456789")]),
            answer(206, &[("content-range", "bytes 10-19/*")], vec![piece(b"0123456789")]),
        ]);
        let stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 10));
        assert!(matches!(stream, Err(ApiError::Decode)), "{stream:?}");
        // Without the total there is no way to tell: the stream is handed over.
        let mut stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 10)).unwrap();
        assert_eq!((stream.start(), stream.total_size()), (10, None));
        assert_eq!(read_all(&mut stream), vec![piece(b"0123456789")]);
    }

    #[test]
    fn a_part_answering_a_request_for_the_whole_file_cannot_be_streamed() {
        let _reset = stand_in(vec![answer(206, &[("content-range", "bytes 0-1/10")], vec![piece(b"ab")])]);
        let stream = block_on(send_stream(Method::GET, "/api/files/song", None, Auth::Public));
        assert!(matches!(stream, Err(ApiError::Decode)), "{stream:?}");
    }

    #[test]
    fn a_range_from_the_beginning_of_an_empty_file_is_no_bytes() {
        let problem_416 = r#"{"title":"The requested range is not in the file.","status":416,"code":"validation_failed"}"#;
        let empty = || answer(416, &[("content-range", "bytes */0"), ("etag", "\"e\"")], vec![piece(problem_416.as_bytes())]);
        let _reset = stand_in(vec![empty(), empty(), empty(), empty(), empty(), empty()]);
        for range in [ByteRange::From { start: 0 }, ByteRange::Span { start: 0, length: 10 }, ByteRange::Last { length: 5 }] {
            let part = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, range)).unwrap();
            assert_eq!(part, FilePart { bytes: Vec::new(), start: 0, total_size: 0, etag: Some("\"e\"".to_string()) }, "{range:?}");
        }
        let mut stream = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 0)).unwrap();
        assert_eq!((stream.start(), stream.total_size(), stream.etag()), (0, Some(0), Some("\"e\"")));
        assert!(read_all(&mut stream).is_empty());
        // Past the beginning there is nothing to give: the server's 416 stands.
        let error = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Public, ByteRange::Span { start: 5, length: 1 })).unwrap_err();
        assert!(error.is_range_not_satisfiable(), "{error:?}");
        let error = block_on(send_stream_from(Method::GET, "/api/files/song", None, Auth::Public, 3)).unwrap_err();
        assert!(error.is_range_not_satisfiable(), "{error:?}");
    }

    #[test]
    fn only_a_416_that_names_a_size_of_zero_means_an_empty_file() {
        assert_eq!(unsatisfied_total("bytes */0"), Some(0));
        assert_eq!(unsatisfied_total(" Bytes */1234 "), Some(1234));
        for value in ["", "bytes", "bytes 0-1/2", "bytes */", "bytes */x", "items */0", "bytes 0/0"] {
            assert_eq!(unsatisfied_total(value), None, "{value:?}");
        }
        let head = |status: u16, range: &str| ResponseHead { status, content_range: Some(range.to_string()), ..ResponseHead::default() };
        assert!(is_empty_file(&head(416, "bytes */0")));
        assert!(!is_empty_file(&head(416, "bytes */10")));
        assert!(!is_empty_file(&head(200, "bytes */0")));
        assert!(!is_empty_file(&ResponseHead { status: 416, ..ResponseHead::default() }));
    }

    #[test]
    fn a_401_on_a_public_route_is_the_answer_and_is_not_retried() {
        let _reset = stand_in(vec![answer(401, &[], Vec::new())]);
        let ended = count_session_ends();
        let error = block_on(send_stream(Method::GET, "/api/files/song", None, Auth::Public)).unwrap_err();
        assert_eq!(error, ApiError::Unauthorized);
        assert_eq!(sent().len(), 1);
        assert_eq!(ended.get(), 0);
    }

    #[test]
    fn a_401_on_a_route_that_needs_sign_in_without_a_refresh_ends_the_session_before_any_stream() {
        // No refresh path: the refresh is refused at once, without a request.
        let _reset = stand_in(vec![answer(401, &[], vec![piece(b"")])]);
        let ended = count_session_ends();
        let error = block_on(send_range(Method::GET, "/api/files/song", None, Auth::Session, ByteRange::From { start: 0 })).unwrap_err();
        assert_eq!(error, ApiError::Unauthorized);
        assert_eq!(sent().len(), 1);
        assert_eq!(ended.get(), 1);
    }

    #[test]
    fn send_stream_delivers_the_body_piece_by_piece_with_its_size() {
        let _reset = stand_in(vec![answer(
            200,
            &[("content-length", "6"), ("etag", "\"v3\"")],
            vec![piece(b"ab"), piece(b""), piece(b"cd"), piece(b"ef")],
        )]);
        let mut stream = block_on(send_stream(Method::GET, "/api/files/song", None, Auth::Public)).unwrap();
        assert_eq!((stream.start(), stream.total_size(), stream.etag()), (0, Some(6), Some("\"v3\"")));
        assert_eq!(block_on(stream.next()), Some(piece(b"ab")));
        assert_eq!(block_on(stream.next()), Some(piece(b"cd")));
        assert_eq!(block_on(stream.next()), Some(piece(b"ef")));
        assert_eq!(block_on(stream.next()), None);
        assert_eq!(block_on(stream.next()), None);
        assert_eq!(sent()[0].range, None);
        assert_eq!(sent()[0].cache, CacheMode::NoCache);
    }

    #[test]
    fn send_stream_with_a_state_changing_method_is_never_stored() {
        let _reset = stand_in(vec![answer(200, &[], vec![piece(b"report")])]);
        let mut stream = block_on(send_stream(Method::POST, "/api/reports", Some("{}".to_string()), Auth::Public)).unwrap();
        assert_eq!(read_all(&mut stream), vec![piece(b"report")]);
        assert_eq!(stream.total_size(), None);
        assert_eq!(sent()[0].cache, CacheMode::NoStore);
    }

    #[test]
    fn a_compressed_answer_has_no_known_total_size() {
        let head = |encoding: Option<&str>| ResponseHead {
            status: 200,
            content_length: Some(500),
            content_encoding: encoding.map(str::to_string),
            ..ResponseHead::default()
        };
        assert_eq!(head(None).whole_size(), Some(500));
        assert_eq!(head(Some("identity")).whole_size(), Some(500));
        assert_eq!(head(Some("")).whole_size(), Some(500));
        assert_eq!(head(Some("br")).whole_size(), None);
        assert_eq!(head(Some("gzip")).whole_size(), None);
    }

    #[test]
    fn an_error_while_the_body_arrives_ends_the_stream() {
        let lost = ApiError::Network { cause: "connection reset".to_string() };
        let _reset = stand_in(vec![answer(200, &[], vec![piece(b"ab"), Err(lost.clone()), piece(b"cd")])]);
        let mut stream = block_on(send_stream(Method::GET, "/api/files/song", None, Auth::Public)).unwrap();
        assert_eq!(read_all(&mut stream), vec![piece(b"ab"), Err(lost)]);
        assert_eq!(block_on(stream.next()), None);
    }

    /// A body whose every piece arrives only after the reader has had to wait once.
    struct Trickle {
        pieces: VecDeque<Vec<u8>>,
        waited: bool,
        waits: Rc<Cell<usize>>,
    }

    impl Stream for Trickle {
        type Item = Result<Vec<u8>, ApiError>;

        fn poll_next(mut self: Pin<&mut Self>, cx: &mut Context<'_>) -> Poll<Option<Self::Item>> {
            if !self.waited {
                self.waited = true;
                self.waits.set(self.waits.get() + 1);
                cx.waker().wake_by_ref();
                return Poll::Pending;
            }
            self.waited = false;
            Poll::Ready(self.pieces.pop_front().map(Ok))
        }
    }

    #[test]
    fn a_stream_hands_over_each_piece_as_it_arrives() {
        let waits = Rc::new(Cell::new(0));
        let trickle = Trickle { pieces: vec![b"one".to_vec(), b"two".to_vec()].into(), waited: false, waits: waits.clone() };
        let mut stream = ByteStream::new(Box::pin(trickle), 0, None, None);
        assert_eq!(block_on(stream.next()), Some(piece(b"one")));
        assert_eq!(waits.get(), 1);
        assert_eq!(block_on(stream.next()), Some(piece(b"two")));
        assert_eq!(waits.get(), 2);
        assert_eq!(block_on(stream.next()), None);
        // Polled directly, a piece that has not arrived yet is Pending.
        let mut cx = Context::from_waker(Waker::noop());
        let mut stream = ByteStream::new(
            Box::pin(Trickle { pieces: vec![b"x".to_vec()].into(), waited: false, waits: Rc::new(Cell::new(0)) }),
            0,
            None,
            None,
        );
        assert!(Pin::new(&mut stream).poll_next(&mut cx).is_pending());
        assert_eq!(Pin::new(&mut stream).poll_next(&mut cx), Poll::Ready(Some(piece(b"x"))));
    }

    #[test]
    fn a_stream_made_from_pieces_reports_what_it_was_given() {
        let mut stream = ByteStream::from_pieces(vec![piece(b"12"), piece(b""), piece(b"34")], 40, Some(44)).with_etag("\"v9\"");
        assert_eq!((stream.start(), stream.total_size(), stream.etag()), (40, Some(44), Some("\"v9\"")));
        assert_eq!(read_all(&mut stream), vec![piece(b"12"), piece(b"34")]);
        assert_eq!(ByteStream::from_pieces(Vec::new(), 0, None).etag(), None);
        let debug = format!("{stream:?}");
        assert!(debug.contains("start: 40") && debug.contains("ended: true"), "{debug}");
    }

    // ---- On a page that is prerendered -------------------------------------------------------

    use crate::prerender::{answers, requests_in_flight};
    use crate::prerender::tests::{asked_once, Attaching};

    fn an_answer() -> Result<OpenResponse, ApiError> {
        answer(200, &[], vec![piece(b"7")])
    }

    fn sent_so_far() -> usize {
        STAND_IN.with(|cell| cell.borrow().as_ref().map_or(0, |server| server.sent.len()))
    }

    #[test]
    fn what_every_visitor_may_read_is_asked_while_the_page_is_drawn() {
        let _server = stand_in(vec![an_answer(), an_answer()]);
        let _attaching = Attaching::begin();
        assert_eq!(asked_once(send_json::<i32>(Method::GET, "/api/a", None, Auth::Public)), Poll::Ready(Ok(7)));
        assert_eq!(asked_once(send_bytes(Method::GET, "/api/b", None, Auth::Public)), Poll::Ready(Ok(b"7".to_vec())));
        assert_eq!(requests_in_flight(), 0);
    }

    #[test]
    fn a_request_that_needs_sign_in_or_changes_state_waits_until_the_application_is_attached() {
        let _server = stand_in(vec![an_answer(), an_answer()]);
        let attaching = Attaching::begin();
        let mut signed_in = std::pin::pin!(send_json::<i32>(Method::GET, "/api/mine", None, Auth::Session));
        let mut change = std::pin::pin!(send_empty(Method::POST, "/api/visits", None, Auth::Public));
        let mut cx = Context::from_waker(Waker::noop());
        assert!(signed_in.as_mut().poll(&mut cx).is_pending());
        assert!(change.as_mut().poll(&mut cx).is_pending());
        assert_eq!((sent_so_far(), requests_in_flight()), (0, 0), "nothing is sent, and the page does not wait for it");
        attaching.end();
        assert_eq!(signed_in.poll(&mut cx), Poll::Ready(Ok(7)));
        assert_eq!(change.poll(&mut cx), Poll::Ready(Ok(())));
        assert_eq!(sent_so_far(), 2);
    }

    /// The page carries these answers until this is dropped.
    struct Carrying;

    impl Carrying {
        fn these(answers: &[(&str, &str)]) -> Carrying {
            answers::carry_for_tests(answers);
            Carrying
        }
    }

    impl Drop for Carrying {
        fn drop(&mut self) {
            answers::carry_for_tests(&[]);
        }
    }

    #[test]
    fn a_page_that_carries_an_answer_gives_it_in_place_of_the_request() {
        let _server = stand_in(vec![an_answer()]);
        let _page = Carrying::these(&[("/api/a?b=1", "[3, 4]"), ("/api/none", "")]);
        let list = || send_json::<Vec<i32>>(Method::GET, "/api/a?b=1", None, Auth::Public);
        assert_eq!(asked_once(list()), Poll::Ready(Ok(vec![3, 4])));
        assert_eq!(asked_once(list()), Poll::Ready(Ok(vec![3, 4])), "as often as it is asked");
        assert_eq!(asked_once(send_empty(Method::GET, "/api/none", None, Auth::Public)), Poll::Ready(Ok(())));
        assert_eq!((sent_so_far(), requests_in_flight()), (0, 0));
        // Another address is another request.
        assert_eq!(asked_once(send_json::<i32>(Method::GET, "/api/a?b=2", None, Auth::Public)), Poll::Ready(Ok(7)));
        assert_eq!(sent_so_far(), 1);
    }

    #[test]
    fn only_a_public_get_that_is_read_as_text_is_answered_by_the_page() {
        let _server = stand_in(vec![an_answer(), an_answer(), an_answer(), an_answer(), an_answer(), an_answer()]);
        let _page = Carrying::these(&[("/api/a", "1")]);
        assert_eq!(block_on(send_json::<i32>(Method::GET, "/api/a", None, Auth::Session)), Ok(7));
        assert_eq!(block_on(send_json::<i32>(Method::POST, "/api/a", None, Auth::Public)), Ok(7));
        assert_eq!(block_on(send_json::<i32>(Method::GET, "/api/a", Some("{}".to_string()), Auth::Public)), Ok(7));
        assert_eq!(block_on(send_empty(Method::HEAD, "/api/a", None, Auth::Public)), Ok(()));
        assert_eq!(block_on(send_bytes(Method::GET, "/api/a", None, Auth::Public)), Ok(b"7".to_vec()));
        assert!(block_on(send_stream(Method::GET, "/api/a", None, Auth::Public)).is_ok());
        assert_eq!(sent_so_far(), 6);
    }

    #[test]
    fn what_a_page_is_drawn_from_is_kept_and_what_failed_is_noted() {
        let not_found = || answer(404, &[], vec![piece(b"")]);
        let words = || answer(200, &[], vec![piece(b"words")]);
        let _server = stand_in(vec![an_answer(), an_answer(), words(), not_found(), not_found(), not_found(), an_answer()]);
        let _attaching = Attaching::begin();
        let get = |path: &'static str| send_json::<i32>(Method::GET, path, None, Auth::Public);
        assert_eq!(block_on(get("/api/a")), Ok(7));
        assert_eq!(block_on(send_bytes(Method::GET, "/api/file", None, Auth::Public)), Ok(b"7".to_vec()));
        assert_eq!(block_on(get("/api/words")), Err(ApiError::Decode));
        assert!(block_on(get("/api/gone")).is_err());
        assert!(block_on(send_stream(Method::GET, "/api/stream", None, Auth::Public)).is_err());
        let range = ByteRange::From { start: 0 };
        assert!(block_on(send_range(Method::GET, "/api/part", None, Auth::Public, range)).is_err());
        assert!(block_on(send_stream_from(Method::GET, "/api/whole", None, Auth::Public, 0)).is_err());
        let asked = answers::take();
        let kept: Vec<&str> = asked.answers.iter().map(|(address, _)| address.as_str()).collect();
        assert_eq!(kept, ["/api/a", "/api/words"], "a file is not carried");
        let failed: Vec<&str> = asked.failures.iter().map(|failure| failure.address.as_str()).collect();
        assert_eq!(failed, ["/api/words", "/api/gone", "/api/stream", "/api/part", "/api/whole"]);
    }

    #[test]
    fn a_session_is_not_renewed_before_the_application_is_attached() {
        let _reset = Reset;
        let attaching = Attaching::begin();
        let mut refresh = std::pin::pin!(refresh_session());
        let mut cx = Context::from_waker(Waker::noop());
        assert!(refresh.as_mut().poll(&mut cx).is_pending());
        attaching.end();
        assert_eq!(refresh.poll(&mut cx), Poll::Ready(RefreshOutcome::Refused));
    }

    #[test]
    fn a_stream_counts_as_a_request_while_a_piece_of_it_is_awaited() {
        /// Nothing the first time it is asked, then a piece, then nothing again.
        struct Slow(usize);
        impl Stream for Slow {
            type Item = Result<Vec<u8>, ApiError>;
            fn poll_next(mut self: Pin<&mut Self>, _cx: &mut Context<'_>) -> Poll<Option<Self::Item>> {
                self.0 += 1;
                if self.0 == 2 {
                    Poll::Ready(Some(Ok(vec![1])))
                } else {
                    Poll::Pending
                }
            }
        }
        let mut stream = ByteStream::new(Box::pin(Slow(0)), 0, None, None);
        assert_eq!(requests_in_flight(), 0, "a stream that is only held");
        assert!(asked_once(stream.next()).is_pending());
        assert_eq!(requests_in_flight(), 1);
        assert_eq!(asked_once(stream.next()), Poll::Ready(Some(Ok(vec![1]))));
        assert_eq!(requests_in_flight(), 0);
        assert!(asked_once(stream.next()).is_pending());
        drop(stream);
        assert_eq!(requests_in_flight(), 0);
    }

    #[test]
    fn outside_a_browser_a_request_without_a_backend_says_what_to_set() {
        let _reset = Reset;
        reset_for_tests();
        if std::env::var_os(crate::prerender::backend::ADDRESS_VARIABLE).is_some() {
            return; // Somebody runs the tests with a backend; `backend` has tests of its own.
        }
        let Err(ApiError::NotSent { cause }) = block_on(send_json::<i32>(Method::GET, "/api/a", None, Auth::Public)) else {
            panic!("it cannot be sent")
        };
        assert!(cause.contains(crate::prerender::backend::ADDRESS_VARIABLE), "{cause}");
    }
}
