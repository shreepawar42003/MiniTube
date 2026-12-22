using Microsoft.AspNetCore.Mvc;
using MiniTube.Api.DTOs.Request;
using MiniTube.Api.DTOs.Response;
using MiniTube.Api.Interfaces;

namespace MiniTube.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class UsersController : ControllerBase
    {
        private readonly IUserService _userService;

        public UsersController(IUserService userService)
        {
            _userService = userService;
        }

        [HttpPost]
        public async Task<ActionResult<UserResponseDto>> CreateUser(
            [FromBody] CreateUserRequest request,
            CancellationToken cancellationToken)
        {
            if (request.Username.Trim().Length < 3)
            {
                ModelState.AddModelError("Username", "Username must contain at least 3 characters.");
                return ValidationProblem(ModelState);
            }

            var user = await _userService.CreateUserAsync(
                request,
                cancellationToken);

            if (user is null)
                return Conflict("Email already exists.");

            return CreatedAtAction(
                nameof(GetUserById),
                new { id = user.Id },
                user);
        }

        [HttpPost("login")]
        public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken cancellationToken)
        {
            var session = await _userService.LoginAsync(request, cancellationToken);
            if (session is null) return Unauthorized("Invalid email or password.");
            Response.Cookies.Append("mt-media", session.Token, MediaCookie(session.ExpiresAtUtc));
            return Ok(session);
        }

        [HttpPost("logout")]
        public IActionResult Logout()
        {
            Response.Cookies.Delete("mt-media", MediaCookie(null));
            return NoContent();
        }

        private CookieOptions MediaCookie(DateTime? expires) => new()
        {
            Path = "/api/videos", HttpOnly = true, Secure = Request.IsHttps,
            SameSite = SameSiteMode.Strict, Expires = expires
        };

        [HttpGet("{id:int}")]
        public async Task<ActionResult<UserResponseDto>> GetUserById(
            int id,
            CancellationToken cancellationToken)
        {
            if (id <= 0)
                return BadRequest("Invalid user ID.");

            var user = await _userService.GetUserByIdAsync(
                id,
                cancellationToken);

            if (user is null)
                return NotFound();

            return Ok(user);
        }
    }
}
