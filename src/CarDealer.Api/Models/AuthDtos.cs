namespace CarDealer.Api.Models;


public record RegisterRequest(string Email, string Password);
public record LoginRequest(string Email, string Password);


public class AuthResponse
{
public string Token { get; set; } = string.Empty;
public DateTime ExpiresAtUtc { get; set; }
public string[] Roles { get; set; } = Array.Empty<string>();
}