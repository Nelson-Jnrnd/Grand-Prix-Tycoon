using GrandPrixTycoon.Application.Game.RaceWeekend;
using GrandPrixTycoon.TrackLayoutTool.Infrastructure;

namespace GrandPrixTycoon.TrackLayoutTool.Models;

public sealed class MinisectorEditorItem : ObservableObject
{
    private int _sequence;
    private string _label = string.Empty;
    private double _startDistanceMeters;
    private double _endDistanceMeters;
    private MinisectorPhase _phase;
    private MinisectorSpeedClass _speedClass;
    private double _tireStress;
    private double _reliabilityStress;
    private double _energyRelevance;
    private string? _notes;

    public int Sequence
    {
        get => _sequence;
        set => SetProperty(ref _sequence, value);
    }

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public double StartDistanceMeters
    {
        get => _startDistanceMeters;
        set => SetProperty(ref _startDistanceMeters, value);
    }

    public double EndDistanceMeters
    {
        get => _endDistanceMeters;
        set => SetProperty(ref _endDistanceMeters, value);
    }

    public MinisectorPhase Phase
    {
        get => _phase;
        set => SetProperty(ref _phase, value);
    }

    public MinisectorSpeedClass SpeedClass
    {
        get => _speedClass;
        set => SetProperty(ref _speedClass, value);
    }

    public double TireStress
    {
        get => _tireStress;
        set => SetProperty(ref _tireStress, value);
    }

    public double ReliabilityStress
    {
        get => _reliabilityStress;
        set => SetProperty(ref _reliabilityStress, value);
    }

    public double EnergyRelevance
    {
        get => _energyRelevance;
        set => SetProperty(ref _energyRelevance, value);
    }

    public string? Notes
    {
        get => _notes;
        set => SetProperty(ref _notes, value);
    }
}
