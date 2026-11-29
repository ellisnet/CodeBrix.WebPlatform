using CodeBrix.WebPlatform.Core.Mapping;
using CodeBrix.WebPlatform.Core.Tests.FileSources;

//The request marker WireRequestMarkerAttributeTests reads back from this assembly.
[assembly: WireRequestMarker("Example App")]

//The file sources FileSourceRegistryTests reads back from this assembly.
[assembly: WireFileSource(typeof(MemoryFileSource), FileSourceAccess.AllowAnonymous)]
[assembly: WireFileSource(typeof(MemoryFileSource), FileSourceAccess.Authorize, Name = "private-files", Policy = "staff")]
