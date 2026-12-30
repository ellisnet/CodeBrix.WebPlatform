//! Whether the application is still being attached to a page that arrived already drawn.
//!
//! A prerendered page is drawn ahead of time, on a machine without a browser. The application then
//! starts in the visitor's browser, draws the same page in its own memory and is attached to the
//! elements on screen, which only works when it drew THE SAME page. So whatever a browser can
//! answer and the build machine cannot - is WebGPU there, how wide is the window, what time is it,
//! who is signed in - is answered neither on the build machine nor before the application is
//! attached. Code that asks such a question waits for [`attached`] first, and draws its "not known
//! yet" state until then:
//!
//! ```no_run
//! # async fn ask_the_browser() -> bool { true }
//! # async fn known() {
//! codebrix_webplatform_types::attach::attached().await;
//! let answer = ask_the_browser().await;
//! # }
//! ```
//!
//! On a page that did not arrive already drawn, and in any program that is not the build machine's
//! renderer, nothing is ever being attached: [`attached`] is ready at once and costs nothing.
//!
//! It lives here, not in the shared crate, so that a package of the platform's family can wait for
//! the attach without the browser-bound crate, and so that everything on the page waits for the
//! same one. The platform calls [`begin`] and [`end`]; an application and a family package do not.
//!
//! std only: compiles and is tested on the host.

use std::cell::{Cell, RefCell};
use std::future::Future;
use std::pin::Pin;
use std::task::{Context, Poll, Waker};

thread_local! {
    static ATTACHING: Cell<bool> = const { Cell::new(false) };
    static WAITERS: RefCell<Vec<Waker>> = const { RefCell::new(Vec::new()) };
}

/// Whether the application is being attached right now, for code that cannot wait. True for as long
/// as the program runs when it is the build machine's renderer.
pub fn attaching() -> bool {
    ATTACHING.try_with(Cell::get).unwrap_or(false)
}

/// Resolves once the application is attached: at once when nothing is being attached, never on the
/// build machine.
pub fn attached() -> Attached {
    Attached(())
}

/// The future of [`attached`].
#[derive(Debug)]
#[must_use = "a future does nothing unless it is awaited"]
pub struct Attached(());

impl Future for Attached {
    type Output = ();

    fn poll(self: Pin<&mut Self>, context: &mut Context<'_>) -> Poll<()> {
        if !attaching() {
            return Poll::Ready(());
        }
        // Cloned before the registry is taken: a waker's clone is code this crate does not know.
        let waker = context.waker().clone();
        let kept = WAITERS.try_with(|waiters| {
            let mut waiters = waiters.borrow_mut();
            if waiters.iter().any(|waiter| waiter.will_wake(&waker)) {
                return Some(waker);
            }
            waiters.push(waker);
            None
        });
        drop(kept);
        Poll::Pending
    }
}

/// For the platform: the application is being attached from now on (or a page is being drawn on the
/// build machine, which never ends it). To be called before anything of the application asks.
pub fn begin() {
    let _ = ATTACHING.try_with(|attaching| attaching.set(true));
}

/// For the platform: the application is live. Everyone who waits is woken, after the registry has
/// been released, so what they do may use it. Calling it again, or without [`begin`], does nothing.
pub fn end() {
    let _ = ATTACHING.try_with(|attaching| attaching.set(false));
    let waiters = WAITERS.try_with(RefCell::take).unwrap_or_default();
    for waiter in waiters {
        waiter.wake();
    }
}

#[cfg(test)]
mod tests {
    use std::sync::atomic::{AtomicUsize, Ordering};
    use std::sync::Arc;
    use std::task::Wake;

    use super::*;

    /// A waker that counts, and that looks into the registry while it is being woken.
    #[derive(Default)]
    struct Woken(AtomicUsize);

    impl Wake for Woken {
        fn wake(self: Arc<Self>) {
            assert!(!attaching());
            end();
            self.0.fetch_add(1, Ordering::SeqCst);
        }
    }

    fn poll(future: &mut Attached, woken: &Arc<Woken>) -> Poll<()> {
        let waker = Waker::from(woken.clone());
        Pin::new(future).poll(&mut Context::from_waker(&waker))
    }

    #[test]
    fn with_nothing_to_attach_it_is_ready_at_once() {
        let woken = Arc::new(Woken::default());
        assert!(!attaching());
        assert_eq!(poll(&mut attached(), &woken), Poll::Ready(()));
    }

    #[test]
    fn it_waits_for_the_attach_and_is_woken_once() {
        let woken = Arc::new(Woken::default());
        begin();
        let mut waiting = attached();
        assert!(attaching());
        assert_eq!(poll(&mut waiting, &woken), Poll::Pending);
        assert_eq!(poll(&mut waiting, &woken), Poll::Pending);
        assert_eq!(woken.0.load(Ordering::SeqCst), 0);
        end();
        assert_eq!(woken.0.load(Ordering::SeqCst), 1);
        assert_eq!(poll(&mut waiting, &woken), Poll::Ready(()));
    }

    #[test]
    fn everyone_who_waits_is_woken() {
        let (one, other) = (Arc::new(Woken::default()), Arc::new(Woken::default()));
        begin();
        assert_eq!(poll(&mut attached(), &one), Poll::Pending);
        assert_eq!(poll(&mut attached(), &other), Poll::Pending);
        end();
        assert_eq!((one.0.load(Ordering::SeqCst), other.0.load(Ordering::SeqCst)), (1, 1));
    }

    #[test]
    fn an_end_without_a_begin_does_nothing() {
        end();
        assert!(!attaching());
    }
}
