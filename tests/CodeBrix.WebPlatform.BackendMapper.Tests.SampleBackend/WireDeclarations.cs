using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Tests.FileSourceAddIn;
using SampleBackend.FileSources;

//The value the sample backend demands in X-Requested-With on every request that changes state.
[assembly: WireRequestMarker("SampleApp")]

//Two file sources: the add-in's, whose type lives in an assembly of its own, open to everyone under
//the name made from its type's name ("sample-art"); and one of the backend's own, for staff, named
//"type" (a Rust keyword, so its module is r#type).
[assembly: WireFileSource(typeof(SampleArtFileSource), FileSourceAccess.AllowAnonymous)]
[assembly: WireFileSource(typeof(StaffReports), FileSourceAccess.Authorize, Name = "type", Policy = "staff")]
