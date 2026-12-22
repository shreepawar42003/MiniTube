using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using Microsoft.IdentityModel.Tokens;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services;

public sealed class TokenService(SymmetricSecurityKey key)
{
    public const string Issuer = "MiniTube";
    public const string Audience = "MiniTube.Web";

    public (string Token, DateTime ExpiresAtUtc) Issue(User user)
    {
        var expires = DateTime.UtcNow.AddHours(1);
        var token = new JwtSecurityToken(Issuer, Audience,
            [new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture))],
            expires: expires, signingCredentials: new SigningCredentials(key, SecurityAlgorithms.HmacSha256));
        return (new JwtSecurityTokenHandler().WriteToken(token), expires);
    }
}
