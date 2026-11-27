using Microsoft.IdentityModel.JsonWebTokens;
using System.Collections.Generic;
using System.Security.Claims;

namespace Rentar.Modules.Identity.Infrastructure.Security;

public static class ClaimExtensions
{
    extension(ICollection<Claim> claims)
    {
        public void AddEmail(string email)
        {
            claims.Add(new Claim(JwtRegisteredClaimNames.Email, email));
        }

        public void AddName(string name)
        {
            claims.Add(new Claim(ClaimTypes.Name, name));
        }

        public void AddNameIdentifier(string nameIdentifier)
        {
            claims.Add(new Claim(ClaimTypes.NameIdentifier, nameIdentifier));
        }

        public void AddRoles(IEnumerable<string> roles)
        {
            foreach (var role in roles)
            {
                claims.Add(new Claim(ClaimTypes.Role, role));
            }
        }
    }
}
