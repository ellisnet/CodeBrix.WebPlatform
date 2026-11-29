namespace CodeBrix.WebPlatform.Core.Mapping;

/// <summary>
/// Who may call a file source the backend declares with
/// <see cref="WireFileSourceAttribute"/>: the platform's rule that every address of the backend
/// says who may call it, in the words of ASP.NET Core's two attributes.
/// </summary>
public enum FileSourceAccess
{
    /// <summary>Anyone, signed in or not: the source's addresses are served like an action marked <c>[AllowAnonymous]</c>.</summary>
    AllowAnonymous = 1,

    /// <summary>
    /// A signed-in user only: the source's addresses are served like an action marked
    /// <c>[Authorize]</c> (the application's default policy, or the one named in
    /// <see cref="WireFileSourceAttribute.Policy"/>), and the generated frontend code renews an
    /// expired session for them as it does for every action that needs sign-in.
    /// </summary>
    Authorize = 2,
}
