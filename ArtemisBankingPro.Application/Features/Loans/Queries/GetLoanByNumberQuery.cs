using ArtemisBankingPro.Application.DTOs.Loan;
using ArtemisBankingPro.Domain.Entities;
using MediatR;

namespace ArtemisBankingPro.Application.Features.Loans.Queries
{
    public class GetLoanByNumberQuery : IRequest<LoanResponseDto>
    {
        public string LoanNumber { get; set; } = string.Empty;

        /// <summary>Si se indica, solo se devuelve el préstamo cuando pertenece a ese cliente.</summary>
        public int? ClientId { get; set; }
    }
}
