using GrandPrixTycoon.Domain.Management.Contracts;

namespace GrandPrixTycoon.Domain.Tests.Contracts
{
    public class ContractTests
    {
        private static readonly DateOnly Start = new(2025, 1, 1);
        private static readonly DateOnly End = new(2025, 12, 31);

        [Fact]
        public void Constructor_Throws_WhenStartAfterEnd()
        {
            Assert.Throws<ArgumentException>(() =>
                new Contract(End, Start, 1_000_000m, Party.Team, Party.Employee));
        }

        [Fact]
        public void Constructor_Throws_WhenSalaryNonPositive()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() =>
                new Contract(Start, End, 0m, Party.Team, Party.Employee));
        }

        [Fact]
        public void Constructor_Throws_WhenPartiesSame()
        {
            Assert.Throws<ArgumentException>(() =>
                new Contract(Start, End, 1_000_000m, Party.Team, Party.Team));
        }

        [Fact]
        public void AddExitClause_AddsClause()
        {
            var contract = BuildContract();

            var clause = contract.AddExitClause("Standard exit", Party.Employee, new AlwaysTrueCondition(), 3);

            Assert.Contains(contract.ExitClauses, c => c.Id == clause.Id && c.NoticePeriodMonths == 3);
        }

        [Fact]
        public void AddExitClause_ValidatesNoticePeriod()
        {
            var contract = BuildContract();

            Assert.Throws<ArgumentOutOfRangeException>(() =>
                contract.AddExitClause("Invalid", Party.Team, new AlwaysTrueCondition(), -1));
        }

        [Fact]
        public void RemoveExitClause_RemovesWhenExists()
        {
            var contract = BuildContract();
            var clause = contract.AddExitClause("Standard exit", Party.Employee, new AlwaysTrueCondition(), 3);

            var removed = contract.RemoveExitClause(clause.Id);

            Assert.True(removed);
            Assert.DoesNotContain(contract.ExitClauses, c => c.Id == clause.Id);
        }

        [Fact]
        public void RemoveExitClause_ReturnsFalseWhenMissing()
        {
            var contract = BuildContract();
            var removed = contract.RemoveExitClause(Guid.NewGuid());

            Assert.False(removed);
        }

        private static Contract BuildContract()
            => new(Start, End, 1_000_000m, Party.Team, Party.Employee);
    }
}
