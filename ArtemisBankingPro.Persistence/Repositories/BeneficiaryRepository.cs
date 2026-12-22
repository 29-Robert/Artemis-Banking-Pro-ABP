using ArtemisBankingPro.Application.DTOs.Beneficiaries;
using ArtemisBankingPro.Application.Interfaces.Repositories;
using ArtemisBankingPro.Domain.Entities;
using ArtemisBankingPro.Persistence.Contexts;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ArtemisBankingPro.Persistence.Repositories
{
    public class BeneficiaryRepository : GenericRepository<Beneficiary>, IBeneficiaryRepository
    {
        public BeneficiaryRepository(ApplicationDbContext dbContext) : base(dbContext)
        {
        }

        public async Task<IEnumerable<Beneficiary>> GetByClientAsync(int clientId)
        {
            return await _dbContext.Set<Beneficiary>()
                .Where(b => b.ClientId == clientId)
                .ToListAsync();
        }

        public async Task<IReadOnlyList<BeneficiaryDto>> GetWithHolderByClientAsync(int clientId)
        {
            return await (from b in _dbContext.Beneficiaries
                          join a in _dbContext.SavingsAccounts on b.BeneficiaryAccountNumber equals a.AccountNumber
                          where b.ClientId == clientId
                          orderby a.User.FirstName, a.User.LastName
                          select new BeneficiaryDto
                          {
                              Id = b.Id,
                              AccountNumber = b.BeneficiaryAccountNumber,
                              FirstName = a.User.FirstName,
                              LastName = a.User.LastName
                          }).ToListAsync();
        }
    }
}
