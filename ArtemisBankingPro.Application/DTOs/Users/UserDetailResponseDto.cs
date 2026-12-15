using System;

namespace ArtemisBankingPro.Application.DTOs.Users
{
    /// <summary>
    /// Respuesta de GET /api/users/{id}. Nunca incluye el hash de la contraseña.
    /// </summary>
    public class UserDetailResponseDto
    {
        public string Id { get; set; } = string.Empty;
        public string UserName { get; set; } = string.Empty;
        public string Identification { get; set; } = string.Empty;
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public UserMainAccountDto? MainAccount { get; set; }
    }

    public class UserMainAccountDto
    {
        public string AccountNumber { get; set; } = string.Empty;
        public decimal Balance { get; set; }
        public bool IsPrincipal { get; set; }
        public string Status { get; set; } = string.Empty;
    }
}
