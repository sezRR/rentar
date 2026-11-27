using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Rentar.Modules.Identity.Application.Auth;
using Rentar.Modules.Identity.Application.Common.Interfaces;
using Rentar.Modules.Identity.Domain;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Security.Claims;

namespace Rentar.Modules.Identity.Infrastructure.Security;

public class JwtHelper(IOptions<TokenOptions> tokenOptions, TimeProvider timeProvider) : ITokenHelper
{
    private static readonly JsonWebTokenHandler TokenHandler = new();

    private readonly TokenOptions _tokenOptions = tokenOptions.Value;
    private readonly TimeProvider _timeProvider = timeProvider;

    public AccessToken CreateToken(User user, List<OperationClaim> operationClaims)
    {
        // Worked out per token: the helper is a singleton, so a value fixed at construction would expire every token issued later.
        var now = _timeProvider.GetUtcNow();
        var expiration = now.AddMinutes(_tokenOptions.AccessTokenExpiration);

        var token = TokenHandler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _tokenOptions.Issuer,
            Audience = _tokenOptions.Audience,
            IssuedAt = now.UtcDateTime,
            NotBefore = now.UtcDateTime,
            Expires = expiration.UtcDateTime,
            Subject = new ClaimsIdentity(SetClaims(user, operationClaims)),
            SigningCredentials = SecurityKeyHelper.CreateSigningCredentials(SecurityKeyHelper.CreateSecurityKey(_tokenOptions.SecurityKey))
        });

        return new AccessToken(token, expiration);
    }

    private static List<Claim> SetClaims(User user, List<OperationClaim> operationClaims)
    {
        var claims = new List<Claim>();
        claims.AddNameIdentifier(user.Id.ToString(CultureInfo.InvariantCulture));
        claims.AddEmail(user.Email);
        claims.AddName($"{user.FirstName} {user.LastName}");
        claims.AddRoles(operationClaims.Select(c => c.Name));
        return claims;
    }
}
