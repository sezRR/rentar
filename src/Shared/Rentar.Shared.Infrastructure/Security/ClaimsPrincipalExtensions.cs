using System.Collections.Generic;
using System.Linq;
using System.Security.Claims;

namespace Rentar.Shared.Infrastructure.Security;

public static class ClaimsPrincipalExtensions
{
    extension(ClaimsPrincipal claimsPrincipal)
    {
        public List<string> Claims(string claimType)
        {
            return claimsPrincipal?.FindAll(claimType)?.Select(x => x.Value).ToList();
        }

        public List<string> ClaimRoles()
        {
            return claimsPrincipal?.Claims(ClaimTypes.Role);
        }
    }
}
