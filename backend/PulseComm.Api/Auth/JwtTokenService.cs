using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.IdentityModel.Tokens;
using PulseComm.Api.Domain;

namespace PulseComm.Api.Auth;

public sealed class JwtTokenService(IConfiguration configuration)
{
    public string GenerateToken(User user)
    {
        var secret = configuration["Jwt:Secret"]
                     ?? "super-secret-dev-key-change-in-production-min-32-chars";
        var issuer = configuration["Jwt:Issuer"] ?? "PulseComm";
        var audience = configuration["Jwt:Audience"] ?? "PulseCommClient";

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secret));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new(JwtRegisteredClaimNames.UniqueName, user.Username),
            new(JwtRegisteredClaimNames.Email, user.Email)
        ];

        var token = new JwtSecurityToken(
            issuer: issuer,
            audience: audience,
            claims: claims,
            expires: DateTime.UtcNow.AddHours(12),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}