namespace GrandPrixTycoon.Domain.Game;

/// <summary>
/// Represents a player's game session - the core aggregate for game state.
/// </summary>
public sealed class GameSession
{
    public GameSession(
        Guid id,
        string name,
        int seriesId,
        string seriesName,
        int teamId,
        string teamName,
        DateOnly currentDate,
        int currentSeasonId,
        GameStatus status,
        DateTimeOffset createdAt,
        DateTimeOffset lastPlayedAt,
        SeasonPhase phase = SeasonPhase.PreSeason,
        int currentRound = 0)
    {
        Id = id == Guid.Empty ? Guid.NewGuid() : id;
        Name = string.IsNullOrWhiteSpace(name)
            ? throw new ArgumentException("Game name is required.", nameof(name))
            : name;
        SeriesId = seriesId;
        SeriesName = seriesName ?? throw new ArgumentNullException(nameof(seriesName));
        TeamId = teamId;
        TeamName = teamName ?? throw new ArgumentNullException(nameof(teamName));
        CurrentDate = currentDate;
        CurrentSeasonId = currentSeasonId;
        Status = status;
        CreatedAt = createdAt;
        LastPlayedAt = lastPlayedAt;
        Phase = phase;
        CurrentRound = currentRound;
    }

    public Guid Id { get; }
    public string Name { get; private set; }

    // Selected series and team (references to SQLite data)
    public int SeriesId { get; }
    public string SeriesName { get; }
    public int TeamId { get; }
    public string TeamName { get; }

    // Game time tracking
    public DateOnly CurrentDate { get; private set; }
    public int CurrentSeasonId { get; private set; }

    // Season progression
    public SeasonPhase Phase { get; private set; }
    public int CurrentRound { get; private set; }

    // Session metadata
    public GameStatus Status { get; private set; }
    public DateTimeOffset CreatedAt { get; }
    public DateTimeOffset LastPlayedAt { get; private set; }

    /// <summary>
    /// Advances the game date to a new date.
    /// </summary>
    public void AdvanceTo(DateOnly newDate)
    {
        if (newDate < CurrentDate)
            throw new ArgumentException("Cannot move backwards in time.", nameof(newDate));

        CurrentDate = newDate;
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Transitions to a new season.
    /// </summary>
    public void TransitionToSeason(int newSeasonId, DateOnly seasonStartDate)
    {
        CurrentSeasonId = newSeasonId;
        CurrentDate = seasonStartDate;
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Updates the last played timestamp.
    /// </summary>
    public void MarkAsPlayed()
    {
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Transitions the season to a new phase.
    /// </summary>
    public void SetPhase(SeasonPhase phase)
    {
        if (phase <= Phase)
            throw new ArgumentException($"Cannot transition from {Phase} to {phase}.", nameof(phase));

        Phase = phase;
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Marks a race round as completed.
    /// </summary>
    public void CompleteRound(int round)
    {
        if (round <= CurrentRound)
            throw new ArgumentException($"Round {round} is not after current round {CurrentRound}.", nameof(round));

        CurrentRound = round;
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Renames the game session.
    /// </summary>
    public void Rename(string newName)
    {
        if (string.IsNullOrWhiteSpace(newName))
            throw new ArgumentException("Game name is required.", nameof(newName));

        Name = newName;
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    public void SetStatus(GameStatus status)
    {
        if (Status == status)
            return;

        Status = status;
        LastPlayedAt = DateTimeOffset.UtcNow;
    }

    /// <summary>
    /// Creates a new game session with initial state.
    /// </summary>
    public static GameSession Create(
        string name,
        int seriesId,
        string seriesName,
        int teamId,
        string teamName,
        int startingSeasonId,
        DateOnly startingDate)
    {
        return new GameSession(
            Guid.NewGuid(),
            name,
            seriesId,
            seriesName,
            teamId,
            teamName,
            startingDate,
            startingSeasonId,
            GameStatus.Active,
            DateTimeOffset.UtcNow,
            DateTimeOffset.UtcNow);
    }
}
