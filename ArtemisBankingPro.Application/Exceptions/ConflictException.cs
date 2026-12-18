using System;

namespace ArtemisBankingPro.Application.Exceptions
{
    /// <summary>
    /// El recurso choca con uno existente, por ejemplo usuario, correo o cédula duplicados (HTTP 409).
    /// </summary>
    public class ConflictException : Exception
    {
        public ConflictException(string message) : base(message)
        {
        }
    }
}
