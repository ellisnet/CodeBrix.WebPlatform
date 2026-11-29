using CodeBrix.RustTools.Projects;

namespace CodeBrix.WebPlatform.FrontendBuilder.Crates;

/// <summary>
/// A package of a frontend's resolution under the name of a provided crate, in a version no
/// provider provides (<see cref="CrateConflicts.Find"/>).
/// </summary>
/// <param name="Name">The crate's name.</param>
/// <param name="Version">Its version.</param>
/// <param name="Package">cargo's metadata of it; null when the metadata does not list it (it
/// then counts as one the build can compile).</param>
internal sealed record SecondCopy(string Name, string Version, CargoMetadataPackage Package);
