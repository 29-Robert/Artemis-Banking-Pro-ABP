using ArtemisBankingPro.Application.DTOs.CreditCard;
using Xunit;

namespace ArtemisBankingPro.Tests.Features.Creditcard
{
    public class CreditCardResponseSecurityTests
    {
        [Fact]
        public void Response_DoesNotExposeCvcNorFullCardNumber()
        {
            var names = typeof(CreditCardResponseDto).GetProperties().Select(p => p.Name).ToList();

            Assert.DoesNotContain(names, n => n.Contains("Cvc", StringComparison.OrdinalIgnoreCase));
            Assert.DoesNotContain("CardNumber", names);
        }
    }
}
