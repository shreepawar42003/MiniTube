using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using MiniTube.Api.Data;
using MiniTube.Api.DTOs.Requests;
using MiniTube.Api.DTOs.Responses;
using MiniTube.Api.Interfaces;
using MiniTube.Api.Models;

namespace MiniTube.Api.Services
{
    public class UserService : IUserService
    {
        private readonly AppDbContext _context;
        private readonly IPasswordHasher<User> _passwordHasher;

        public UserService(
            AppDbContext context,
            IPasswordHasher<User> passwordHasher)
        {
            _context = context;
            _passwordHasher = passwordHasher;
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

            await _context.SaveChangesAsync(cancellationToken);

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