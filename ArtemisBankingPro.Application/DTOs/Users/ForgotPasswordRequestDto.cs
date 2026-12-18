namespace ArtemisBankingPro.Application.DTOs.Users
{
    /// <summary>
    /// Body de POST /account/get-reset-token.
    /// </summary>
    public class ForgotPasswordRequestDto
    {
        public string UserName { get; set; } = string.Empty;
    }
}
