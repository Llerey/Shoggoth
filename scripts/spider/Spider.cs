using Godot;
using System.Collections.Generic;

// Editor values are SI. Jolt's near-zero inertia test discards tensors of
// gram-scale parts in kg m². Solve in grams, metres and seconds.
public partial class Spider : Node3D
{
    public const float GramsPerKg = 1000f;
    private const string Stiffness = "angular_spring_x/stiffness";
    private const string Damping = "angular_spring_x/damping";
    private readonly Dictionary<Generic6DofJoint3D, float> _springs = new();
    private readonly List<SoftJoint> _soft = new();
    private float _display;
    private float _phase;
    [Export(PropertyHint.Range,"0.1,100,0.1")] public float PreloadN { get; set; } = 4f;
    public float TotalGrams { get; private set; }

    public override void _EnterTree()
    {
        TotalGrams = 0;
        foreach (var child in GetChildren())
        {
            if (child is RigidBody3D body)
            {
                body.Mass *= GramsPerKg;
                TotalGrams += body.Mass;
                body.MaxContactsReported = 8;
                body.ContactMonitor = true;
            }
            if (child is Generic6DofJoint3D joint && joint.Get("angular_spring_x/enabled").AsBool())
            {
                _springs.Add(joint, joint.Get(Stiffness).AsSingle());
                joint.Set(Damping, joint.Get(Damping).AsSingle() * GramsPerKg);
            }
        }
        foreach (var joint in _springs.Keys)
            if (joint.Get("angular_spring_y/enabled").AsBool())
                foreach (var key in new[]{"angular_spring_y/stiffness","angular_spring_y/damping"})
                    joint.Set(key, joint.Get(key).AsSingle() * GramsPerKg);
        foreach (var (joint,k) in _springs) joint.Set(Stiffness,k*GramsPerKg);
    }

    public override void _Ready()
    {
        _soft.Add(new SoftJoint(this, "Pedicel", 0));
        foreach (string side in new[] { "L", "R" })
        {
            _soft.Add(new SoftJoint(this, side+"Chelicera", -11));
            _soft.Add(new SoftJoint(this, side+"Fang", -21));
            _soft.Add(new SoftJoint(this, side+"Palp", -10));
            _soft.Add(new SoftJoint(this, side+"PalpMid", -12));
            _soft.Add(new SoftJoint(this, side+"PalpTip", 9));
        }
    }

    public override void _PhysicsProcess(double delta)
    {
        float dt = (float)delta;
        _phase += dt;
        _display = Mathf.MoveToward(_display, Input.IsPhysicalKeyPressed(Key.T) ? 1f : 0f, dt*4);
        for (int i = 0; i < _soft.Count; i++)
        {
            float probe = (i-1)%5 >= 2 ? .18f * Mathf.Sin(_phase*5 + i*1.25f) : 0;
            _soft[i].Step(_display + (1-_display)*probe);
        }
    }

    public override void _ExitTree()
    {
        foreach (var child in GetChildren())
            if (child is RigidBody3D body) body.Mass /= GramsPerKg;
        foreach (var (joint, stiffness) in _springs)
        {
            joint.Set(Stiffness, stiffness);
            joint.Set(Damping, joint.Get(Damping).AsSingle() / GramsPerKg);
        }
        foreach (var joint in _springs.Keys)
            if (joint.Get("angular_spring_y/enabled").AsBool())
                foreach (var key in new[]{"angular_spring_y/stiffness","angular_spring_y/damping"})
                    joint.Set(key, joint.Get(key).AsSingle() / GramsPerKg);
        _springs.Clear();
        _soft.Clear();
    }
}
