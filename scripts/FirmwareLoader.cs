using Godot;
using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

[StructLayout(LayoutKind.Sequential)]
public struct SensorFrame
{
    public Vector3 Acceleration, Gyro;
    public int RangeMm;
    public uint Contacts;
}

[InlineArray(8)]
public struct LegCommands
{
    private float _first;
}

[StructLayout(LayoutKind.Sequential)]
public struct NeuralOutput
{
    public LegCommands Pulls;
    public LegCommands Yaw;
    public int Mode;
    public int Active;
    public float Motion;
}

public sealed class FirmwareLoader : IDisposable
{
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate nint CreateWorm();
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate void FreeWorm(nint worm);
    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate NeuralOutput ThinkFunction(nint worm, SensorFrame scan, byte stimulus, float dt);

    [UnmanagedFunctionPointer(CallingConvention.Cdecl)]
    private delegate Vector2 PointFunction(float x, float y, float nx, float ny, float nz);
    private readonly PointFunction _point;

    public Vector2 PointBall(Vector2 tilt, Vector3 direction)
    {
        ObjectDisposedException.ThrowIf(_library == 0, this);
        return _point(tilt.X, tilt.Y, direction.X, direction.Y, direction.Z);
    }

    private readonly ThinkFunction _think;
    private readonly FreeWorm _free;
    private nint _worm;
    private nint _library;


    public FirmwareLoader(string path)
    {
        _library = NativeLibrary.Load(ProjectSettings.GlobalizePath(path));
        try
        {
            _point = Marshal.GetDelegateForFunctionPointer<PointFunction>(
                NativeLibrary.GetExport(_library, "point_ball"));
            _think = Marshal.GetDelegateForFunctionPointer<ThinkFunction>(
                NativeLibrary.GetExport(_library, "worm_step"));
            _free = Marshal.GetDelegateForFunctionPointer<FreeWorm>(
                NativeLibrary.GetExport(_library, "worm_free"));
            _worm = Marshal.GetDelegateForFunctionPointer<CreateWorm>(
                NativeLibrary.GetExport(_library, "worm_new"))();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public NeuralOutput Think(SensorFrame scan, byte stimulus, float seconds)
    {
        ObjectDisposedException.ThrowIf(_library == 0, this);
        return _think(_worm, scan, stimulus, seconds);
    }

    public void Dispose()
    {
        if (_library == 0) return;
        if (_worm != 0) _free(_worm);
        NativeLibrary.Free(_library);
        _library = 0;
    }
}
