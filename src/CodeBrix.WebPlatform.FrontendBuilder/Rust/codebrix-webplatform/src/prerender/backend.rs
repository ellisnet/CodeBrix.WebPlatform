//! Where the backend is, for an application that runs outside a browser: on the build machine,
//! where its pages are drawn ahead of time. In a browser it is the page's own origin.

/// The environment variable that names the backend whose answers the pages are drawn from, as
/// `http://<host>:<port>`: no path. Whoever starts the renderer sets it; nothing else reads it, and
/// a browser build does not know it.
pub const ADDRESS_VARIABLE: &str = "CODEBRIX_WEBPLATFORM_PRERENDER_BACKEND";

/// The address [`ADDRESS_VARIABLE`] holds, without a slash at its end; or what is wrong with it,
/// and what to do.
#[cfg(not(target_arch = "wasm32"))]
pub(crate) fn address() -> Result<String, String> {
    read(std::env::var(ADDRESS_VARIABLE).ok().as_deref())
}

#[cfg(not(target_arch = "wasm32"))]
fn read(value: Option<&str>) -> Result<String, String> {
    let value = value.map(str::trim).unwrap_or_default();
    if value.is_empty() {
        return Err(format!(
            "outside a browser there is no page whose origin the backend could be at: set the environment variable \
             {ADDRESS_VARIABLE} to the backend's address, such as http://127.0.0.1:5000"
        ));
    }
    let address = value.strip_suffix('/').unwrap_or(value);
    let host = address.strip_prefix("http://").or_else(|| address.strip_prefix("https://"));
    match host {
        Some(host) if !host.is_empty() && !host.contains(['/', '?', '#']) => Ok(address.to_string()),
        _ => Err(format!(
            "the environment variable {ADDRESS_VARIABLE} is {value:?}, which is not the address of a backend: write \
             http://, the host and the port, and no path, such as http://127.0.0.1:5000"
        )),
    }
}

#[cfg(test)]
mod tests {
    use super::*;

    #[test]
    fn an_address_is_taken_with_or_without_the_slash_at_its_end() {
        for value in ["http://127.0.0.1:5000", "http://127.0.0.1:5000/", " http://127.0.0.1:5000/ "] {
            assert_eq!(read(Some(value)).as_deref(), Ok("http://127.0.0.1:5000"), "{value:?}");
        }
        assert_eq!(read(Some("https://localhost")).as_deref(), Ok("https://localhost"));
    }

    #[test]
    fn without_an_address_it_says_what_to_set() {
        for value in [None, Some(""), Some("  ")] {
            assert!(read(value).unwrap_err().contains("set the environment variable CODEBRIX_WEBPLATFORM_PRERENDER_BACKEND"));
        }
    }

    #[test]
    fn what_is_not_an_address_is_refused_with_what_to_write() {
        for value in ["127.0.0.1:5000", "http://", "/api", "http://host/portal", "http://host?x", "ftp://host"] {
            let said = read(Some(value)).unwrap_err();
            assert!(said.contains(value) && said.contains("and no path"), "{said}");
        }
    }
}
