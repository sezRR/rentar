using System;

namespace Rentar.Modules.Identity.Application.Auth;

public sealed record AccessToken(string Token, DateTime Expiration);
