namespace MiniTube.Api.DTOs.Response
{
    public class UserResponseDto
    {
        public int Id { get; set; }

        public string Username { get; set; } = string.Empty;

        public DateTime CreatedAtUtc { get; set; }
    }
}
