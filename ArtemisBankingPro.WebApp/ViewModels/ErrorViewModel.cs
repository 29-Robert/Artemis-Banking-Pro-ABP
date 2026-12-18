namespace ArtemisBankingPro.WebApp.ViewModels
{
    /// <summary>Datos de la página de error, tomados de un Problem Details (RFC 7807).</summary>
    public class ErrorViewModel
    {
        public int StatusCode { get; set; } = 500;
        public string Title { get; set; } = "Ha ocurrido un error";
        public string Detail { get; set; } = "Lo sentimos, algo salió mal al procesar su solicitud. Por favor, intente nuevamente.";
        public string? RequestId { get; set; }

        public bool ShowRequestId => !string.IsNullOrEmpty(RequestId);
    }
}
