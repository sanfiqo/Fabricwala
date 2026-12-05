using Microsoft.EntityFrameworkCore;
using Sanfiqo.Identity;
using TextileConnect.Infrastructure.Persistence;

namespace TextileConnect.Api;

public sealed class AuthBusinessProfileReader(MarketplaceDbContext db) : IAuthBusinessProfileReader
{
    public async Task<AuthBusinessProfile?> ReadAsync(string userId, CancellationToken cancellationToken = default)
    {
        var business = await db.BusinessUsers.Where(x => x.UserId == userId)
            .Join(db.Businesses, x => x.BusinessId, x => x.Id, (_, value) => new
            {
                value.Id, value.BusinessType, value.DisplayName, value.VerificationStatus,
                value.RejectionNote, value.BusinessKind
            })
            .SingleOrDefaultAsync(cancellationToken);
        return business is null ? null : new AuthBusinessProfile(business.Id, business.BusinessType.ToString(),
            business.DisplayName, business.VerificationStatus.ToString(), business.RejectionNote, business.BusinessKind?.ToString());
    }
}
