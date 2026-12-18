using System;

namespace ArtemisBankingPro.Application.Exceptions
{
    /// <summary>
    /// Regla de negocio incumplida (HTTP 400). Su mensaje se muestra tal cual al usuario.
    /// </summary>
    public class BusinessException : Exception
    {
        public BusinessException(string message) : base(message)
        {
        }
    }
}
