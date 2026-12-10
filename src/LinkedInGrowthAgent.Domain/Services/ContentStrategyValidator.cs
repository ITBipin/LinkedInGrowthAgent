using LinkedInGrowthAgent.Domain.Common;
using LinkedInGrowthAgent.Domain.Entities;

namespace LinkedInGrowthAgent.Domain.Services;

public static class ContentStrategyValidator
{
    public static void EnsureDistributionEquals100(IEnumerable<ContentPillar> pillars)
    {
        var active = pillars.Where(p => p.IsActive).ToList();
        if (active.Count == 0)
            throw new DomainException("At least one active content pillar is required.", "STRATEGY_EMPTY");

        foreach (var p in active)
        {
            if (p.TargetPercentage < 0 || p.TargetPercentage > 100)
                throw new DomainException($"Pillar '{p.Name}' percentage must be between 0 and 100.", "INVALID_PERCENTAGE");
        }

        var sum = active.Sum(p => p.TargetPercentage);
        if (Math.Abs(sum - 100m) > 0.01m)
            throw new DomainException($"Active content pillar percentages must sum to 100%. Current sum: {sum}%.", "STRATEGY_SUM_INVALID");
    }
}
