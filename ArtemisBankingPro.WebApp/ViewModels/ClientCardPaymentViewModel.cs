using System.ComponentModel.DataAnnotations;

namespace ArtemisBankingPro.WebApp.ViewModels
{
    /// <summary>Pago del cliente a su tarjeta. Usa el Id: el número completo no sale del servidor.</summary>
    public class ClientCardPaymentViewModel
    {
        [Required(ErrorMessage = "El número de cuenta origen es requerido.")]
        public string SourceAccountNumber { get; set; } = string.Empty;

        public int CardId { get; set; }

        [Required(ErrorMessage = "El monto es requerido.")]
        [Range(0.01, double.MaxValue, ErrorMessage = "El monto a pagar debe ser mayor que cero.")]
        public decimal Amount { get; set; }
    }
}
