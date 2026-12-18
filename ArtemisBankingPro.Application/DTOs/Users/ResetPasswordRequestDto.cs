namespace ArtemisBankingPro.Application.DTOs.Users
{
    /// <summary>
    /// Body de POST /account/reset-password.
    /// </summary>
    public class ResetPasswordRequestDto
    {
        public string UserId { get; set; } = string.Empty;
        public string Token { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public string ConfirmPassword { get; set; } = string.Empty;
    }
}
