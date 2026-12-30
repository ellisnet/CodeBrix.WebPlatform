using System;
using System.IO;

namespace CodeBrix.WebPlatform.PageList;

/// <summary>
/// <c>dotnet exec --runtimeconfig &lt;backend&gt;.runtimeconfig.json --depsfile &lt;backend&gt;.deps.json
/// CodeBrix.WebPlatform.PageList.dll &lt;backend&gt;.dll &lt;answer file&gt;</c>: asks the backend's
/// page classes for the pages of the site and writes them into the answer file
/// (<see cref="PageListFormat"/>). Started by CodeBrix.WebPlatform.FrontendBuilder.
/// </summary>
internal static class Program
{
    private static int Main(string[] arguments)
    {
        if (arguments.Length != 2)
        {
            Console.Error.WriteLine("This program is started by CodeBrix.WebPlatform.FrontendBuilder: <the backend's assembly> <the file to write>.");
            return 2;
        }

        //Shared, so that FrontendBuilder can read what is there, and remove it, when it has stopped this program.
        using (var answer = new PageListWriter(new FileStream(arguments[1], FileMode.Create, FileAccess.Write, FileShare.ReadWrite | FileShare.Delete)))
        {
            try
            {
                var backend = BackendAssembly.Load(Path.GetFullPath(arguments[0]));
                PageLister.Run(SitePagesClasses.Find(BackendAssembly.WithReferences(backend)), answer);
                answer.End();
            }
            catch (PageListException exception)
            {
                answer.Failure(exception.Message);
            }
        }

        //A thread the backend's code started must not keep the program alive.
        Environment.Exit(0);
        return 0;
    }
}
