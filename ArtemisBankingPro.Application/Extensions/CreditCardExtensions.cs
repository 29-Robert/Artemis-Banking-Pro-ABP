using ArtemisBankingPro.Domain.Entities;
using System;

namespace ArtemisBankingPro.Application.Extensions
{
    public static class CreditCardExtensions
    {
        /// <summary>La tarjeta vale hasta el último día del mes de vencimiento.</summary>
        public static bool IsExpired(this CreditCard card)
        {
            if (!int.TryParse(card.ExpirationYear, out var year) || !int.TryParse(card.ExpirationMonth, out var month))
            {
                return true;
            }

            var expirationDate = new DateTime(year, month, 1).AddMonths(1).AddSeconds(-1);
            return DateTime.UtcNow > expirationDate;
        }
    }
}
