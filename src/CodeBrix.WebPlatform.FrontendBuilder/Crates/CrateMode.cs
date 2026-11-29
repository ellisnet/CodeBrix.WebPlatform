namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// Where the frontend's crates come from, chosen with
/// <see cref="PlatformFrontendOptions.CrateMode"/>. Either way the application keeps a small
/// <c>Cargo.toml</c> and its own <c>Cargo.lock</c>.
/// </summary>
public enum CrateMode
{
    /// <summary>
    /// The default: the frontend uses only the platform's crates (the shared crate's
    /// dependencies and the Dioxus features the platform offers). They are written into the
    /// frontend as a vendor folder and cargo is told to build from it, OFFLINE: nothing is
    /// downloaded, and a crate that is not among them is an error.
    /// </summary>
    PlatformCratesOnly = 0,

    /// <summary>
    /// The application adds crates of its own from crates.io, BESIDE the platform's crates and
    /// the registered crate bundles' crates, which it still uses exactly as in the default mode.
    /// Materializing (and <see cref="PlatformFrontend.BuildAsync(FrontendConfiguration, string, System.Threading.CancellationToken)"/>
    /// / <see cref="PlatformFrontend.ServeAsync(System.Threading.CancellationToken)"/>) works out
    /// the crates each frontend adds - cargo resolves it against crates.io with every provided
    /// crate fixed at its provided version - and puts them into the same vendor folder, from
    /// which cargo then builds OFFLINE; nothing is fetched when the folder already serves the
    /// frontend. The crates behind the frontend's own features count too. A crate whose
    /// requirement, or whose dependency's requirement, brings a second version of a provided
    /// crate that a frontend build compiles (for the browser, or a build script's or proc
    /// macro's on the build machine) is refused with a <see cref="FrontendBuildException"/> that
    /// explains it; a second version only other platforms need is vendored and never compiled.
    /// A git dependency, or one on a registry other than crates.io, is refused (the build is
    /// offline from the one vendor folder). The frontend's Cargo.lock is never written while the
    /// crates are worked out (that is done in a temporary copy).
    /// </summary>
    ApplicationAddsCrates = 1,
}
