using ArtemisBankingPro.Application.Common;
using Xunit;

namespace ArtemisBankingPro.Tests.Common
{
    public class BankClockTests
    {
        [Fact]
        public void ToLocal_RestaCuatroHoras() =>
            Assert.Equal(new DateTime(2026, 12, 21, 22, 30, 0), BankClock.ToLocal(new DateTime(2026, 12, 22, 2, 30, 0)));

        [Fact]
        public void TodayUtcRange_StartsAtLocalMidnight_FourHoursAfterUtcMidnight()
        {
            var (start, end) = BankClock.TodayUtcRange(new DateTime(2026, 3, 10, 15, 0, 0, DateTimeKind.Utc));

            Assert.Equal(new DateTime(2026, 3, 10, 4, 0, 0, DateTimeKind.Utc), start);
            Assert.Equal(new DateTime(2026, 3, 11, 4, 0, 0, DateTimeKind.Utc), end);
        }

        [Fact]
        public void TodayUtcRange_At9pmLocal_IsStillTheSameDay()
        {
            // 11/03 01:00 UTC son las 9:00 p. m. del 10/03 en República Dominicana.
            var (start, _) = BankClock.TodayUtcRange(new DateTime(2026, 3, 11, 1, 0, 0, DateTimeKind.Utc));

            Assert.Equal(new DateTime(2026, 3, 10, 4, 0, 0, DateTimeKind.Utc), start);
        }

        [Fact]
        public void TodayUtcRange_HasNoDaylightSavingShift()
        {
            var (winter, _) = BankClock.TodayUtcRange(new DateTime(2026, 1, 15, 12, 0, 0, DateTimeKind.Utc));
            var (summer, _) = BankClock.TodayUtcRange(new DateTime(2026, 7, 15, 12, 0, 0, DateTimeKind.Utc));

            Assert.Equal(4, winter.Hour);
            Assert.Equal(4, summer.Hour);
        }
    }
}
