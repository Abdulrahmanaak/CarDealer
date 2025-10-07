using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using CarDealer.Api.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Tokens;


namespace CarDealer.Api.Services;


public class JwtTokenService
{
private readonly IConfiguration _config;


public JwtTokenService(IConfiguration config)
{
_config = config;
}


public string CreateToken(ApplicationUser user, IList<string> roles)
{
var issuer = _config["Jwt:Issuer"]!;
var audience = _config["Jwt:Audience"]!;
var key = _config["Jwt:Key"]!;
var expiresMinutes = int.TryParse(_config["Jwt:ExpiresMinutes"], out var m) ? m : 60;


var claims = new List<Claim>
{
new(JwtRegisteredClaimNames.Sub, user.Id),
new(JwtRegisteredClaimNames.Email, user.Email ?? string.Empty),
new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
};
foreach (var r in roles)
claims.Add(new Claim(ClaimTypes.Role, r));


var creds = new SigningCredentials(
new SymmetricSecurityKey(Encoding.UTF8.GetBytes(key)),
SecurityAlgorithms.HmacSha256);


var token = new JwtSecurityToken(
issuer: issuer,
audience: audience,
claims: claims,
expires: DateTime.UtcNow.AddMinutes(expiresMinutes),
signingCredentials: creds);


return new JwtSecurityTokenHandler().WriteToken(token);
}
}