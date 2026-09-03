using System.Threading;
using System.Threading.Tasks;
using IdentityService.Domain;
using Microsoft.EntityFrameworkCore;

namespace IdentityService.Application;

public interface IIdentityDbContext
{
    DbSet<User> Users { get; }
    DbSet<RefreshToken> RefreshTokens { get; }
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
