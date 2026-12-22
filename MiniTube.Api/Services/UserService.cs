using Microsoft.Data.SqlClient;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Data;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Interfaces;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services
{
    public class UserService : IUserService
    {
        private readonly AppDbContext _context;
        private readonly TokenService _tokens;
        private readonly IPasswordHasher<User> _passwordHasher;

        public UserService(
            AppDbContext context,
            IPasswordHasher<User> passwordHasher, TokenService tokens)
        {
            _context = context;
            _tokens = tokens;
            _passwordHasher = passwordHasher;
        }

        public async Task<LoginResponse?> LoginAsync(LoginRequest request, CancellationToken cancellationToken)
        {
            var email = request.Email.Trim().ToLowerInvariant();
            var user = await _context.Users.SingleOrDefaultAsync(u => u.Email == email, cancellationToken);
            if (user is null)
                return null;

            var verification = _passwordHasher.VerifyHashedPassword(user, user.PasswordHash, request.Password);
            if (verification == PasswordVerificationResult.Failed)
                return null;

            if (verification == PasswordVerificationResult.SuccessRehashNeeded)
            {
                user.PasswordHash = _passwordHasher.HashPassword(user, request.Password);
                await _context.SaveChangesAsync(cancellationToken);
            }

            var (token, expires) = _tokens.Issue(user);
            return new LoginResponse(token, expires, new UserResponseDto
            {
                Id = user.Id,
                Username = user.Username,
                CreatedAtUtc = user.CreatedAtUtc
            });
        }

        public async Task<UserResponseDto?> CreateUserAsync(
            CreateUserRequest request,
            CancellationToken cancellationToken = default)
        {
            var normalizedEmail = request.Email
                .Trim()
                .ToLowerInvariant();

            var emailExists = await _context.Users
                .AnyAsync(
                    u => u.Email == normalizedEmail,
                    cancellationToken);

            if (emailExists)
                return null;

            var user = new User
            {
                Username = request.Username.Trim(),
                Email = normalizedEmail,
                CreatedAtUtc = DateTime.UtcNow
            };

            user.PasswordHash = _passwordHasher.HashPassword(
                user,
                request.Password);

            _context.Users.Add(user);
            try
            {
                await _context.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException ex) when (ex.InnerException is SqlException { Number: 2601 or 2627 })
            {
                return null;
            }

            return new UserResponseDto
            {
                Id = user.Id,
                Username = user.Username,
                CreatedAtUtc = user.CreatedAtUtc
            };
        }

        public async Task<UserResponseDto?> GetUserByIdAsync(
            int id,
            CancellationToken cancellationToken = default)
        {
            return await _context.Users
                .AsNoTracking()
                .Where(u => u.Id == id)
                .Select(u => new UserResponseDto
                {
                    Id = u.Id,
                    Username = u.Username,
                    CreatedAtUtc = u.CreatedAtUtc
                })
                .FirstOrDefaultAsync(cancellationToken);
        }
    }
}
