using System;

namespace ArtemisBankingPro.Application.Exceptions
{
    /// <summary>
    /// El usuario está identificado, pero no tiene permiso para la acción solicitada (HTTP 403).
    /// </summary>
    public class ForbiddenAccessException : Exception
    {
        public ForbiddenAccessException(string message) : base(message)
        {
        }
    }
}
