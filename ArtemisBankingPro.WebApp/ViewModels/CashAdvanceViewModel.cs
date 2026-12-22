using System.ComponentModel.DataAnnotations;

namespace ArtemisBankingPro.WebApp.ViewModels
{
    public class CashAdvanceViewModel
    {
        [Required(ErrorMessage = "La cuenta de destino es requerida.")]
        [Display(Name = "Depositar en Cuenta")]
        public string SourceAccountNumber { get; set; } = string.Empty;

        public int CardId { get; set; }

        [Required(ErrorMessage = "El monto es requerido.")]
        [Range(0.01, double.MaxValue, ErrorMessage = "El monto del avance debe ser mayor que cero.")]
        [Display(Name = "Monto del Avance (RD$)")]
        public decimal Amount { get; set; }
    }
}
