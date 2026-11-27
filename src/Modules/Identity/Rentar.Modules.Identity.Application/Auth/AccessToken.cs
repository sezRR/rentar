using System;

namespace Rentar.Modules.Identity.Application.Auth;

/// <summary>A signed JWT and the moment it expires, in UTC.</summary>
public sealed record AccessToken(string Token, DateTimeOffset Expiration);
