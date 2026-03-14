using GrandPrixTycoon.TrackLayoutTool.Infrastructure;

namespace GrandPrixTycoon.TrackLayoutTool.Models;

public sealed class GeometryPointEditorItem : ObservableObject
{
    private int _sequence;
    private double _x;
    private double _y;
    private double _distanceMeters;

    public int Sequence
    {
        get => _sequence;
        set => SetProperty(ref _sequence, value);
    }

    public double X
    {
        get => _x;
        set => SetProperty(ref _x, value);
    }

    public double Y
    {
        get => _y;
        set => SetProperty(ref _y, value);
    }

    public double DistanceMeters
    {
        get => _distanceMeters;
        set => SetProperty(ref _distanceMeters, value);
    }
}
