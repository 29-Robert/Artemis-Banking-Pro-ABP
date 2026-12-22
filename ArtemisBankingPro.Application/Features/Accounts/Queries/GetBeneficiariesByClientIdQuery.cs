using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using MediatR;
using System.Collections.Generic;

namespace ArtemisBankingPro.Application.Features.Accounts.Queries
{
    public class GetBeneficiariesByClientIdQuery : IRequest<IEnumerable<BeneficiaryDto>>
    {
        public int ClientId { get; set; }
    }
}
