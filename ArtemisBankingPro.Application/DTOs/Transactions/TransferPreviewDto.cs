namespace ArtemisBankingPro.Application.DTOs.Transactions
{
    /// <summary>Datos que ve el cliente en la pantalla de confirmación, antes de mover dinero.</summary>
    public class TransferPreviewDto
    {
        public string DestinationHolderFullName { get; set; } = string.Empty;
    }
}
