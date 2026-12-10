using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Pos.Api.Models;
using Pos.Api.Data;
using System.Security.Cryptography;
using System.Text;

namespace Pos.Api.Controllers;

[ApiController]
[Route("api/auth")]
public class AuthController : ControllerBase
{
    private readonly AppDbContext _context;

    public AuthController(AppDbContext context)
    {
        _context = context;
    }

    [HttpPost("login")]
    public async Task<ActionResult<User>> Login([FromBody] LoginRequest request)
    {
        var email = (request.Email ?? string.Empty).Trim().ToLowerInvariant();
        var password = request.Password ?? string.Empty;
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(u => u.Email.Trim().ToLower() == email);

        if (user == null || !VerifyPassword(password, user.PasswordHash))
        {
            return Unauthorized("Invalid email or password");
        }

        return Ok(new AuthUserDto
        {
            Id = user.Id,
            Email = user.Email,
            Name = user.Name,
            Role = user.Role
        });
    }

    public static string HashPassword(string password)
    {
        // Simple salted SHA256 hash for local desktop app (better than plaintext).
        // For production multi-user internet deployment, replace with ASP.NET Identity/PBKDF2.
        var salt = RandomNumberGenerator.GetBytes(16);
        var hash = SHA256.HashData(salt.Concat(Encoding.UTF8.GetBytes(password)).ToArray());
        return $"sha256${Convert.ToBase64String(salt)}${Convert.ToBase64String(hash)}";
    }

    private static bool VerifyPassword(string password, string stored)
    {
        if (string.IsNullOrWhiteSpace(stored)) return false;
        // Backward-compat for old seeded/plaintext values.
        if (!stored.StartsWith("sha256$", StringComparison.Ordinal))
        {
            return string.Equals(stored, password, StringComparison.Ordinal);
        }

        var parts = stored.Split('$');
        if (parts.Length != 3) return false;
        try
        {
            var salt = Convert.FromBase64String(parts[1]);
            var expected = Convert.FromBase64String(parts[2]);
            var actual = SHA256.HashData(salt.Concat(Encoding.UTF8.GetBytes(password)).ToArray());
            return CryptographicOperations.FixedTimeEquals(actual, expected);
        }
        catch
        {
            return false;
        }
    }
}

public class LoginRequest
{
    public string Email { get; set; } = string.Empty;
    public string Password { get; set; } = string.Empty;
}

public class AuthUserDto
{
    public string Id { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = string.Empty;
}
