using GrandPrixTycoon.Domain.Management.Car;
using GrandPrixTycoon.Domain.Management.Personnel;

namespace GrandPrixTycoon.Application.Game.Staff;

public interface ITechnicalDepartmentEvaluator
{
    TechnicalDepartmentSnapshot Evaluate(
        string seriesSlug,
        SeriesDevelopmentProfile developmentProfile,
        IReadOnlyList<StaffMember> staff);
}
