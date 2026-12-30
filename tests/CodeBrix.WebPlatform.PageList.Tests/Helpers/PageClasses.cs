using System;
using System.Collections.Generic;
using CodeBrix.WebPlatform.Core.Pages;

namespace CodeBrix.WebPlatform.PageList.Tests.Helpers;

/// <summary>Page classes of every kind a backend may have.</summary>
internal static class PageClasses
{
    internal abstract class Abstract : ISitePages
    {
        public abstract IEnumerable<SitePage> ListPages();
    }

    internal class Generic<T> : ISitePages
    {
        public IEnumerable<SitePage> ListPages() => new[] { new SitePage("/" + typeof(T).Name) };
    }

    internal sealed class Closed : Generic<int>
    {
    }

    internal sealed class Dated : Abstract
    {
        public static readonly DateTimeOffset Date = new(2026, 3, 4, 5, 6, 7, TimeSpan.FromHours(5.5));

        public override IEnumerable<SitePage> ListPages() => new[] { new SitePage("/a", Date), null, new SitePage(null), new SitePage("/b") };
    }

    internal struct Struct : ISitePages
    {
        public IEnumerable<SitePage> ListPages() => new[] { new SitePage("/struct") };
    }

    internal sealed class NeedsSomething : ISitePages
    {
        private readonly string _connection;

        public NeedsSomething(string connection)
        {
            _connection = connection;
        }

        public IEnumerable<SitePage> ListPages() => new[] { new SitePage(_connection) };
    }

    internal sealed class ReturnsNull : ISitePages
    {
        public IEnumerable<SitePage> ListPages() => null;
    }

    internal sealed class Throws : ISitePages
    {
        public IEnumerable<SitePage> ListPages() => throw new InvalidOperationException("No data.", new TimeoutException("Nobody answered."));
    }

    internal sealed class FailsInItsInitializer : ISitePages
    {
        private static readonly int Broken = int.Parse("words");

        public IEnumerable<SitePage> ListPages() => new[] { new SitePage("/" + Broken) };
    }
}
