using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using MediatR;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Application.Features.Accounts.Queries
{
    public class GetBeneficiariesByClientIdQueryHandler(IBeneficiaryRepository beneficiaryRepository) : IRequestHandler<GetBeneficiariesByClientIdQuery, IEnumerable<BeneficiaryDto>>
    {
        public async Task<IEnumerable<BeneficiaryDto>> Handle(GetBeneficiariesByClientIdQuery request, CancellationToken cancellationToken)
        {
            return await beneficiaryRepository.GetWithHolderByClientAsync(request.ClientId);
        }
    }
}
