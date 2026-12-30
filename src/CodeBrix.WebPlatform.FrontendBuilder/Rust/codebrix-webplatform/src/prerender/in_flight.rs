//! How many of the REST client's requests are under way: what tells the build machine's renderer,
//! and the attach in the browser, that a page is not finished yet.

use std::cell::Cell;
#[cfg(not(target_arch = "wasm32"))]
use std::cell::RefCell;

thread_local! {
    static IN_FLIGHT: Cell<usize> = const { Cell::new(0) };
    /// The addresses of those that have one.
    #[cfg(not(target_arch = "wasm32"))]
    static AWAITED: RefCell<Vec<String>> = const { RefCell::new(Vec::new()) };
}

/// How many requests a page is waiting for: each counts from the moment the client takes it up
/// until its answer has been handed over (or it failed, or nobody waits for it any more). A
/// [`ByteStream`](crate::api::ByteStream) counts while a piece of it is waited for, not while it is
/// only held. A request the client holds back until the application is attached does not count: on
/// the build machine it is never made.
pub fn requests_in_flight() -> usize {
    IN_FLIGHT.try_with(Cell::get).unwrap_or(0)
}

/// The addresses a page is waiting for, so that a renderer that gives it up can name them.
#[cfg(all(not(target_arch = "wasm32"), any(feature = "prerender", test)))]
pub(crate) fn awaited() -> Vec<String> {
    AWAITED.try_with(|awaited| awaited.borrow().clone()).unwrap_or_default()
}

/// One request, counted while it is under way and at the latest until it is dropped.
#[derive(Default)]
pub(crate) struct InFlight {
    counted: bool,
    #[cfg(not(target_arch = "wasm32"))]
    address: Option<String>,
}

impl InFlight {
    /// A request for `_address` that is under way from now on.
    pub(crate) fn begin(_address: &str) -> InFlight {
        #[cfg(not(target_arch = "wasm32"))]
        let mut request = {
            let _ = AWAITED.try_with(|awaited| awaited.borrow_mut().push(_address.to_string()));
            InFlight { counted: false, address: Some(_address.to_string()) }
        };
        #[cfg(target_arch = "wasm32")]
        let mut request = InFlight::default();
        request.set(true);
        request
    }

    /// Says whether the request is under way.
    pub(crate) fn set(&mut self, in_flight: bool) {
        if self.counted == in_flight {
            return;
        }
        self.counted = in_flight;
        let _ = IN_FLIGHT.try_with(|count| {
            count.set(if in_flight { count.get() + 1 } else { count.get().saturating_sub(1) });
        });
    }
}

impl Drop for InFlight {
    fn drop(&mut self) {
        self.set(false);
        #[cfg(not(target_arch = "wasm32"))]
        if let Some(address) = self.address.take() {
            let _ = AWAITED.try_with(|awaited| {
                let mut awaited = awaited.borrow_mut();
                if let Some(at) = awaited.iter().position(|known| *known == address) {
                    awaited.remove(at);
                }
            });
        }
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn a_request_counts_from_its_beginning_to_its_end() {
        assert_eq!(requests_in_flight(), 0);
        let one = InFlight::begin("/one");
        let other = InFlight::begin("/other");
        assert_eq!(requests_in_flight(), 2);
        assert_eq!(awaited(), ["/one", "/other"]);
        drop(one);
        assert_eq!(requests_in_flight(), 1);
        assert_eq!(awaited(), ["/other"]);
        drop(other);
        assert!(awaited().is_empty());
        assert_eq!(requests_in_flight(), 0);
    }

    #[test]
    fn a_request_can_come_and_go_and_counts_once() {
        let mut request = InFlight::default();
        assert_eq!(requests_in_flight(), 0);
        request.set(true);
        request.set(true);
        assert_eq!(requests_in_flight(), 1);
        request.set(false);
        request.set(false);
        assert_eq!(requests_in_flight(), 0);
        request.set(true);
        drop(request);
        assert_eq!(requests_in_flight(), 0);
    }
}
