using EcoRoad.Commercial.Domain.Model.Aggregates;
using EcoRoad.Commercial.Domain.Model.ValueObjects;
using EcoRoad.Iam.Application.Internal.CommandServices;
using EcoRoad.Shared.Infrastructure.Persistence.EntityFrameworkCore.Configuration;
using Microsoft.EntityFrameworkCore;

namespace EcoRoad.Commercial.Application.Internal.CommandServices;

/// <summary>Completes the local demo company so seeded IAM users can enter the platform.</summary>
public sealed class CommercialSampleDataSeeder(AppDbContext context)
{
    public async Task SeedIfEmptyAsync(CancellationToken cancellationToken = default)
    {
        var companyId = IamSampleDataSeeder.DemoCompanyId;
        var account = await context.Set<CompanyAccount>()
            .FirstOrDefaultAsync(item => item.Id == companyId, cancellationToken);

        if (account is null)
        {
            account = new CompanyAccount("EcoRoad Demo", "DEM", CompanySegment.Construction)
            {
                Id = companyId
            };
            context.Set<CompanyAccount>().Add(account);
        }

        var subscription = await context.Set<Subscription>()
            .FirstOrDefaultAsync(item => item.CompanyAccountId == companyId, cancellationToken);
        if (subscription is null)
        {
            subscription = new Subscription(companyId, SubscriptionPlan.Professional, BillingCycle.Yearly);
            context.Set<Subscription>().Add(subscription);
        }

        if (subscription.Status != SubscriptionStatus.Active)
        {
            subscription.Activate();
        }
        else if (subscription.CurrentPeriodEnd <= DateTime.UtcNow)
        {
            subscription.Renew();
        }

        account.EnableAccess();
        await context.SaveChangesAsync(cancellationToken);
    }
}
