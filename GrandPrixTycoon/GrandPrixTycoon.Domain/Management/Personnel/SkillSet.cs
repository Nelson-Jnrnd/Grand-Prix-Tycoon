namespace GrandPrixTycoon.Domain.Management.Personnel;

public sealed class SkillSet
{
    private readonly Dictionary<CoreSkill, int> _coreSkills;
    private readonly Dictionary<DomainSkill, int> _domainSkills;

    public SkillSet(
        IReadOnlyDictionary<CoreSkill, int> coreSkills,
        IReadOnlyDictionary<DomainSkill, int> domainSkills)
    {
        _coreSkills = new Dictionary<CoreSkill, int>(coreSkills);
        _domainSkills = new Dictionary<DomainSkill, int>(domainSkills);
    }

    public IReadOnlyDictionary<CoreSkill, int> CoreSkills => _coreSkills;
    public IReadOnlyDictionary<DomainSkill, int> DomainSkills => _domainSkills;

    public int GetCore(CoreSkill skill) =>
        _coreSkills.TryGetValue(skill, out var v) ? v : 0;

    public int GetDomain(DomainSkill skill) =>
        _domainSkills.TryGetValue(skill, out var v) ? v : 0;

    public int OverallRating
    {
        get
        {
            var total = _coreSkills.Values.Sum() + _domainSkills.Values.Sum();
            var count = _coreSkills.Count + _domainSkills.Count;
            return count > 0 ? total / count : 0;
        }
    }
}
