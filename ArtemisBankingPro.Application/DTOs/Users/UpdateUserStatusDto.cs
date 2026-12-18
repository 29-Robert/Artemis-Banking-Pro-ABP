namespace ArtemisBankingPro.Application.DTOs.Users
{
    /// <summary>
    /// Body de PATCH /api/users/{id}/status.
    /// </summary>
    public class UpdateUserStatusDto
    {
        public bool? Status { get; set; }
    }
}
