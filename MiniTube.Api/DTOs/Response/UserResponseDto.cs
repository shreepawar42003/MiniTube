namespace MiniTube.Api.DTOs.Responses
{
    public class UserResponseDto
    {
        public int Id { get; set; }

        public string Username { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; }
    }
}