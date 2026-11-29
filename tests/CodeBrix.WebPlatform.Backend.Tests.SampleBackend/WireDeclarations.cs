using CodeBrix.WebPlatform.Backend.Tests.SampleBackend.FileSources;
using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Tests.FileSourceAddIn;

//The value the sample backend demands in X-Requested-With on every request that changes state.
[assembly: WireRequestMarker("SampleBackend")]

//The file sources the platform backend serves. The add-in's type lives in an assembly of its own:
//open to everyone under the name made from its type's name ("sample-art"), and again under two
//names of the backend's own for a signed-in user and for the "staff" policy.
[assembly: WireFileSource(typeof(SampleArtFileSource), FileSourceAccess.AllowAnonymous)]
[assembly: WireFileSource(typeof(SampleArtFileSource), FileSourceAccess.Authorize, Name = "members")]
[assembly: WireFileSource(typeof(SampleArtFileSource), FileSourceAccess.Authorize, Name = "staff", Policy = "staff")]
//A source of the backend's own that breaks the IFileSource contract in every way it can.
[assembly: WireFileSource(typeof(FaultyFileSource), FileSourceAccess.AllowAnonymous)]
