using System;

namespace ArtemisBankingPro.Application.Common
{
    /// <summary>
    /// "Hoy" según la hora de República Dominicana (UTC-4, sin horario de verano).
    /// Las fechas se guardan en UTC; los indicadores del día deben usar el día local,
    /// si no una operación hecha después de las 8:00 p. m. contaría como del día siguiente.
    /// </summary>
    public static class BankClock
    {
        public static readonly TimeZoneInfo TimeZone = ResolveTimeZone();

        /// <summary>Inicio (incluido) y fin (excluido) del día local actual, expresados en UTC.</summary>
        public static (DateTime StartUtc, DateTime EndUtc) TodayUtcRange(DateTime? utcNow = null)
        {
            var nowUtc = DateTime.SpecifyKind(utcNow ?? DateTime.UtcNow, DateTimeKind.Utc);
            var localDate = TimeZoneInfo.ConvertTimeFromUtc(nowUtc, TimeZone).Date;
            var startUtc = TimeZoneInfo.ConvertTimeToUtc(DateTime.SpecifyKind(localDate, DateTimeKind.Unspecified), TimeZone);
            return (startUtc, startUtc.AddDays(1));
        }

        /// <summary>Convierte una fecha guardada en UTC a la hora local del banco.</summary>
        public static DateTime ToLocal(DateTime utc) =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZone);

        private static TimeZoneInfo ResolveTimeZone()
        {
            // IANA (Linux/macOS y Windows con ICU) y su equivalente de Windows.
            foreach (var id in new[] { "America/Santo_Domingo", "SA Western Standard Time" })
            {
                try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
                catch (TimeZoneNotFoundException) { }
                catch (InvalidTimeZoneException) { }
            }
            return TimeZoneInfo.CreateCustomTimeZone("AST", TimeSpan.FromHours(-4), "Hora de República Dominicana", "AST");
        }
    }
}
