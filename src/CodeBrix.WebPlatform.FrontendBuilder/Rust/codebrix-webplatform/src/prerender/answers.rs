//! The answers a prerendered page was drawn from.
//!
//! ON THE BUILD MACHINE the REST client hands in here what each request of the page was answered:
//! the answers ([`keep`]) for the renderer to write into the page, and the failures ([`failed`]),
//! which make the page one that is not published.
//!
//! IN THE BROWSER the page's answers are read out of it before the application is attached ([`read`]),
//! handed to the client in place of a request ([`carried`]), and forgotten when the application is
//! live ([`forget`]): from then on it asks the backend, as on any page.
//!
//! WHICH REQUESTS. A public GET without a body whose answer is read as a text (JSON, or nothing):
//! what the client says of itself (`comes_with_the_page` in `api/client.rs`). Such a request is
//! told from another by its address with its query, letter by letter, and by nothing else: the
//! client sends no header that could change the answer. Asked twice, it gets the same answer
//! twice. A file (bytes, a stream, a part of one) is not carried: in the browser it is asked for,
//! and the attach waits for it.

#[cfg(target_arch = "wasm32")]
pub(crate) use browser::{carried, forget, read};
#[cfg(not(target_arch = "wasm32"))]
pub(crate) use build::{carried, failed, keep};
#[cfg(all(not(target_arch = "wasm32"), any(feature = "prerender", test)))]
pub(crate) use build::{take, Asked, Failure};

/// In a browser nobody writes the answers into a page.
#[cfg(target_arch = "wasm32")]
#[inline(always)]
pub(crate) fn keep(_address: &str, _body: &str) {}

/// In a browser the page itself shows what became of a request.
#[cfg(target_arch = "wasm32")]
#[inline(always)]
pub(crate) fn failed(_address: &str, _error: &crate::api::ApiError) {}

#[cfg(target_arch = "wasm32")]
mod browser {
    use std::cell::RefCell;
    use std::collections::HashMap;

    use super::super::page_text;

    thread_local! {
        static CARRIED: RefCell<HashMap<String, String>> = RefCell::default();
    }

    /// Takes the answers out of the page. While the page is still as it arrived: binding removes
    /// the marks of its texts, and a page drawn afresh has others.
    pub(crate) fn read() {
        let _ = CARRIED.try_with(|carried| *carried.borrow_mut() = page_text::answers());
    }

    /// The answer the page carries for a GET of this address.
    pub(crate) fn carried(address: &str) -> Option<String> {
        CARRIED.try_with(|carried| carried.borrow().get(address).cloned()).ok().flatten()
    }

    pub(crate) fn forget() {
        let _ = CARRIED.try_with(RefCell::take);
    }
}

#[cfg(not(target_arch = "wasm32"))]
mod build {
    use std::cell::RefCell;

    use crate::api::ApiError;
    use crate::attach;

    /// What became of the requests of a page.
    #[derive(Clone, Debug, Default, PartialEq)]
    pub(crate) struct Asked {
        /// The answers, by the address of the request: in the order they came while they are being
        /// noted, sorted by address when they are handed over ([`take`]).
        pub answers: Vec<(String, String)>,
        /// The addresses that were answered twice, and not the same.
        pub contradicted: Vec<String>,
        pub failures: Vec<Failure>,
    }

    /// A request that failed.
    #[derive(Clone, Debug, PartialEq)]
    pub(crate) struct Failure {
        pub address: String,
        pub error: ApiError,
    }

    thread_local! {
        static ASKED: RefCell<Asked> = const {
            RefCell::new(Asked { answers: Vec::new(), contradicted: Vec::new(), failures: Vec::new() })
        };
        /// The answers a test has a page carry.
        #[cfg(test)]
        static CARRIED: RefCell<Vec<(String, String)>> = const { RefCell::new(Vec::new()) };
    }

    fn note(change: impl FnOnce(&mut Asked)) {
        // In any other native program (a test) nobody is drawing a page.
        if attach::attaching() {
            let _ = ASKED.try_with(|asked| change(&mut asked.borrow_mut()));
        }
    }

    /// Keeps the answer of a GET for the page that is being drawn.
    pub(crate) fn keep(address: &str, body: &str) {
        note(|asked| match asked.answers.iter().find(|(known, _)| known == address) {
            None => asked.answers.push((address.to_string(), body.to_string())),
            Some((_, first)) if first != body && !asked.contradicted.iter().any(|known| known == address) => {
                asked.contradicted.push(address.to_string());
            }
            Some(_) => {}
        });
    }

    /// Notes that a request of the page that is being drawn has failed.
    pub(crate) fn failed(address: &str, error: &ApiError) {
        note(|asked| {
            let failure = Failure { address: address.to_string(), error: error.clone() };
            if !asked.failures.contains(&failure) {
                asked.failures.push(failure);
            }
        });
    }

    /// Hands over what has been noted, and keeps nothing of it. The answers are sorted by address:
    /// requests a page makes at once are answered in an order that differs from run to run, and the
    /// page that is written from them must be the same bytes every time.
    #[cfg(any(feature = "prerender", test))]
    pub(crate) fn take() -> Asked {
        let mut asked = ASKED.try_with(RefCell::take).unwrap_or_default();
        asked.answers.sort_by(|(first, _), (second, _)| first.cmp(second));
        asked
    }

    /// Outside a browser there is no page that carries answers; a test can play one.
    pub(crate) fn carried(_address: &str) -> Option<String> {
        #[cfg(test)]
        return CARRIED.with(|carried| carried.borrow().iter().find(|(known, _)| known == _address).map(|(_, body)| body.clone()));
        #[cfg(not(test))]
        None
    }

    #[cfg(test)]
    pub(crate) fn carry_for_tests(answers: &[(&str, &str)]) {
        CARRIED.with(|carried| *carried.borrow_mut() = answers.iter().map(|(address, body)| (address.to_string(), body.to_string())).collect());
    }
}

#[cfg(all(test, not(target_arch = "wasm32")))]
pub(crate) use build::carry_for_tests;

#[cfg(test)]
mod tests {
    use super::*;
    use crate::api::ApiError;
    use crate::prerender::tests::Attaching;

    #[test]
    fn an_answer_is_kept_once_and_a_different_one_is_noticed() {
        let _attaching = Attaching::begin();
        for (address, body) in [("/a", "1"), ("/b", "2"), ("/a", "1"), ("/a", "3"), ("/a", "4"), ("/a?x", "3")] {
            keep(address, body);
        }
        failed("/c", &ApiError::Decode);
        failed("/c", &ApiError::Decode);
        let pair = |address: &str, body: &str| (address.to_string(), body.to_string());
        assert_eq!(
            take(),
            Asked {
                answers: vec![pair("/a", "1"), pair("/a?x", "3"), pair("/b", "2")],
                contradicted: vec!["/a".to_string()],
                failures: vec![Failure { address: "/c".to_string(), error: ApiError::Decode }],
            }
        );
        assert_eq!(take(), Asked::default());
    }

    #[test]
    fn the_answers_are_handed_over_in_one_order_however_they_came() {
        let _attaching = Attaching::begin();
        keep("/api/start", "1");
        keep("/api/articles", "2");
        let one_way = take();
        keep("/api/articles", "2");
        keep("/api/start", "1");
        let other_way = take();
        assert_eq!(one_way, other_way);
        assert_eq!(one_way.answers[0].0, "/api/articles");
    }

    #[test]
    fn nothing_is_kept_when_no_page_is_being_drawn() {
        keep("/a", "1");
        failed("/a", &ApiError::Decode);
        assert_eq!(take(), Asked::default());
    }
}
