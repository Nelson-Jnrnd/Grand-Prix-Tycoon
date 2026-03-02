using GrandPrixTycoon.Application.Game.Contracts;
using GrandPrixTycoon.Domain.Management.Contracts;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace GrandPrixTycoon.Application.Game.Negotiations;

/// <summary>
/// JSON-serializable snapshot of contract clauses offered in a negotiation proposal.
/// Uses the same condition serialization approach as SqliteContractRepository.
/// </summary>
public sealed class OfferedClausesDocument
{
    public List<OfferedExitClause> ExitClauses { get; set; } = [];
    public List<OfferedBonusClause> BonusClauses { get; set; } = [];
    public OfferedExtensionClause? ExtensionClause { get; set; }

    private static readonly JsonSerializerOptions s_options = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static OfferedClausesDocument Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json)) return new OfferedClausesDocument();
        return JsonSerializer.Deserialize<OfferedClausesDocument>(json, s_options) ?? new OfferedClausesDocument();
    }

    public string Serialize() => JsonSerializer.Serialize(this, s_options);

    public static string Empty => JsonSerializer.Serialize(new OfferedClausesDocument(), s_options);

    /// <summary>Builds an OfferedClausesDocument from an existing contract's current clauses.</summary>
    public static OfferedClausesDocument FromContract(Contract contract)
    {
        var doc = new OfferedClausesDocument();

        foreach (var clause in contract.ExitClauses)
        {
            var (condType, condJson) = SerializeCondition(clause.Condition);
            doc.ExitClauses.Add(new OfferedExitClause
            {
                Id = clause.Id,
                Name = clause.Name,
                InvokedBy = (int)clause.InvokedBy,
                NoticePeriodMonths = clause.NoticePeriodMonths,
                ConditionType = condType,
                ConditionJson = condJson
            });
        }

        foreach (var clause in contract.BonusClauses)
        {
            var (condType, condJson) = SerializeCondition(clause.Condition);
            doc.BonusClauses.Add(new OfferedBonusClause
            {
                Id = clause.Id,
                Name = clause.Name,
                InvokedBy = (int)clause.InvokedBy,
                Amount = clause.Amount,
                ConditionType = condType,
                ConditionJson = condJson
            });
        }

        if (contract.ExtensionClause is { } ext)
        {
            var (condType, condJson) = SerializeCondition(ext.Condition);
            doc.ExtensionClause = new OfferedExtensionClause
            {
                Id = ext.Id,
                Name = ext.Name,
                InvokedBy = (int)ext.InvokedBy,
                ExtendedEndDate = ext.ExtendedEndDate,
                OptionType = (int)ext.OptionType,
                ConditionType = condType,
                ConditionJson = condJson
            };
        }

        return doc;
    }

    public IReadOnlyList<ExitClauseVm> ToExitClauseVms() =>
        ExitClauses.Select(c => new ExitClauseVm(
            c.Id,
            c.Name,
            (ClauseParty)c.InvokedBy == ClauseParty.Team ? "Team" : "Employee",
            c.NoticePeriodMonths,
            FormatConditionSummary(c.ConditionType, c.ConditionJson))).ToList();

    public IReadOnlyList<BonusClauseVm> ToBonusClauseVms() =>
        BonusClauses.Select(c => new BonusClauseVm(
            c.Id,
            c.Name,
            (ClauseParty)c.InvokedBy == ClauseParty.Team ? "Team" : "Employee",
            c.Amount,
            FormatAmount(c.Amount),
            FormatConditionSummary(c.ConditionType, c.ConditionJson))).ToList();

    public ExtensionClauseVm? ToExtensionClauseVm() =>
        ExtensionClause is null ? null : new ExtensionClauseVm(
            ExtensionClause.Id,
            ExtensionClause.Name,
            (ClauseParty)ExtensionClause.InvokedBy == ClauseParty.Team ? "Team" : "Employee",
            ExtensionClause.ExtendedEndDate,
            (OptionType)ExtensionClause.OptionType == OptionType.Unilateral ? "Unilateral" : "Mutual",
            FormatConditionSummary(ExtensionClause.ConditionType, ExtensionClause.ConditionJson));

    /// <summary>Apply this document's clauses to a contract (replaces all existing clauses).</summary>
    public void ApplyToContract(Contract contract)
    {
        // Remove all existing clauses
        foreach (var c in contract.ExitClauses.ToList()) contract.RemoveExitClause(c.Id);
        foreach (var c in contract.BonusClauses.ToList()) contract.RemoveBonusClause(c.Id);
        contract.RemoveExtensionClause();

        // Add offered clauses
        foreach (var c in ExitClauses)
        {
            var condition = DeserializeCondition(c.ConditionType, c.ConditionJson);
            contract.AddExitClause(c.Name, (ClauseParty)c.InvokedBy, condition, c.NoticePeriodMonths);
        }

        foreach (var c in BonusClauses)
        {
            var condition = DeserializeCondition(c.ConditionType, c.ConditionJson);
            contract.AddBonusClause(c.Name, (ClauseParty)c.InvokedBy, condition, c.Amount);
        }

        if (ExtensionClause is { } ext)
        {
            var condition = DeserializeCondition(ext.ConditionType, ext.ConditionJson);
            contract.SetExtensionClause(ext.Name, (ClauseParty)ext.InvokedBy, condition,
                ext.ExtendedEndDate, (OptionType)ext.OptionType);
        }
    }

    private static (string type, string json) SerializeCondition(Condition condition)
    {
        if (condition is AlwaysTrueCondition)
            return ("AlwaysTrue", "{}");

        if (condition is PerformanceCondition p)
        {
            var data = new
            {
                metric = (int)p.Metric,
                sessionType = (int)p.SessionType,
                aggregationType = (int)p.AggregationType,
                @operator = (int)p.Operator,
                targetValue = p.TargetValue,
                timeScope = (int)p.TimeScope,
                lastNWeekends = p.LastNWeekends
            };
            return ("Performance", JsonSerializer.Serialize(data));
        }

        return ("AlwaysTrue", "{}");
    }

    private static Condition DeserializeCondition(string type, string json)
    {
        if (type != "Performance") return new AlwaysTrueCondition();

        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        return new PerformanceCondition(
            (PerformanceMetric)r.GetProperty("metric").GetInt32(),
            (SessionType)r.GetProperty("sessionType").GetInt32(),
            (AggregationType)r.GetProperty("aggregationType").GetInt32(),
            (ComparisonOperator)r.GetProperty("operator").GetInt32(),
            r.GetProperty("targetValue").GetDouble(),
            (TimeScope)r.GetProperty("timeScope").GetInt32(),
            r.TryGetProperty("lastNWeekends", out var lnw) && lnw.ValueKind != JsonValueKind.Null
                ? lnw.GetInt32() : null);
    }

    private static string FormatConditionSummary(string conditionType, string conditionJson)
    {
        if (conditionType != "Performance") return "Always";
        try
        {
            var condition = DeserializeCondition(conditionType, conditionJson);
            return ConditionFormatter.Format(condition);
        }
        catch
        {
            return "Always";
        }
    }

    private static string FormatAmount(decimal amount)
    {
        if (amount >= 1_000_000) return $"${amount / 1_000_000:F1}M";
        if (amount >= 1_000) return $"${amount / 1_000:F0}K";
        return $"${amount:F0}";
    }
}

public sealed class OfferedExitClause
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int InvokedBy { get; set; }
    public int NoticePeriodMonths { get; set; }
    public string ConditionType { get; set; } = "AlwaysTrue";
    public string ConditionJson { get; set; } = "{}";
}

public sealed class OfferedBonusClause
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int InvokedBy { get; set; }
    public decimal Amount { get; set; }
    public string ConditionType { get; set; } = "AlwaysTrue";
    public string ConditionJson { get; set; } = "{}";
}

public sealed class OfferedExtensionClause
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Name { get; set; } = string.Empty;
    public int InvokedBy { get; set; }
    public DateOnly ExtendedEndDate { get; set; }
    public int OptionType { get; set; }
    public string ConditionType { get; set; } = "AlwaysTrue";
    public string ConditionJson { get; set; } = "{}";
}
