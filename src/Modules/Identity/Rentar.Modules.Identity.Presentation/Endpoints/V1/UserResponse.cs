using Rentar.Modules.Identity.Domain;

namespace Rentar.Modules.Identity.Presentation.Endpoints.V1;

/// <summary>
/// A user as v1 sends it: the fields v1 has always sent, in the same order, except the password hash and salt, which
/// no response carries. v1 used to write the entity itself, hash and salt included.
/// </summary>
public sealed record UserResponse(int Id, string FirstName, string LastName, string Email, bool Status)
{
    public static UserResponse From(User user)
    {
        return new UserResponse(user.Id, user.FirstName, user.LastName, user.Email, user.Status);
    }
}
