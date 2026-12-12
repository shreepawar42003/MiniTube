using Microsoft.AspNetCore.Mvc;
using MiniTube.Api.DTOs.Requests;
using MiniTube.Api.DTOs.Responses;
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