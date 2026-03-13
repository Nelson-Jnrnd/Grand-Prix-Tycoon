namespace GrandPrixTycoon.Application.Game.Car;

public interface ISeriesDevelopmentProfileValidator
{
    void ValidateOrThrow(
        IEnumerable<Domain.Management.Car.SeriesDevelopmentProfile> profiles,
        Domain.Management.Car.SeriesDevelopmentProfile defaultProfile);
}
