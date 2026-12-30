using System;
using System.Linq;
using CodeBrix.WebPlatform.Core.Pages;
using CodeBrix.WebPlatform.PageList.Tests.Helpers;
using CodeBrix.WebPlatform.PageList.Tests.SampleData;
using SilverAssertions;
using Xunit;

namespace CodeBrix.WebPlatform.PageList.Tests;

public class SitePagesClassesTests
{
    [Fact]
    public void the_names_the_program_looks_for_are_those_of_Core()
    {
        SitePagesClasses.CoreName.Should().Be(typeof(ISitePages).Assembly.GetName().Name);
        SitePagesClasses.InterfaceName.Should().Be(typeof(ISitePages).FullName);
    }

    [Fact]
    public void Among_takes_what_can_be_made_and_says_why_it_passes_over_the_rest()
    {
        //Act
        var classes = SitePagesClasses.Among(typeof(ISitePages), new[]
        {
            typeof(string), typeof(ISitePages), typeof(PageClasses.Abstract), typeof(PageClasses.Generic<>), typeof(PageClasses.Closed), typeof(PageClasses.Dated),
            typeof(PageClasses.Struct), typeof(PageClasses.NeedsSomething),
        });

        //Assert
        classes.Usable.Should().Equal(typeof(PageClasses.Closed), typeof(PageClasses.Dated), typeof(PageClasses.Struct), typeof(PageClasses.NeedsSomething));
        classes.PassedOver.Should().Equal((typeof(PageClasses.Abstract), "it is abstract"), (typeof(PageClasses.Generic<>), "it has type parameters"));
    }

    [Fact]
    public void Among_finds_nothing_for_a_backend_whose_Core_lacks_the_interface()
        => SitePagesClasses.Among(null, new[] { typeof(PageClasses.Dated) }).Usable.Should().BeEmpty();

    [Fact]
    public void Find_looks_into_the_backends_assembly_first_and_then_into_those_it_uses()
    {
        //Arrange
        var backend = typeof(SitePagesClassesTests).Assembly;

        //Act
        var assemblies = BackendAssembly.WithReferences(backend);
        var classes = SitePagesClasses.Find(assemblies);

        //Assert
        assemblies[0].Should().BeSameAs(backend);
        assemblies.Should().Contain(typeof(ISitePages).Assembly).And.OnlyHaveUniqueItems();
        assemblies.Any(a => a.GetName().Name.StartsWith("System.Runtime", StringComparison.Ordinal)).Should().BeFalse("what is a part of .NET is not looked at");
        classes.Usable.Should().Contain(typeof(PageClasses.Dated));
        classes.Usable[^1].FullName.Should().Be(typeof(SampleSources).Namespace + ".SourcePages");
        classes.Usable.SkipLast(1).Select(t => t.FullName).Should().BeInAscendingOrder(StringComparer.Ordinal);
    }
}
