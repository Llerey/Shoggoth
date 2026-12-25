using Godot;

// Visual strain is confined to the compliant portion of the cast.
public sealed class SoftJoint
{
    private readonly RigidBody3D _parent, _child;
    private readonly MeshInstance3D _mesh;
    private readonly Vector3 _localPivot;
    private readonly bool _bridge;
    private readonly float _amplitude;
    private readonly Generic6DofJoint3D _joint;

    public SoftJoint(Node3D spider, string name, float degrees)
    {
        _joint = spider.GetNode<Generic6DofJoint3D>(name+"Joint");
        _parent = _joint.GetNode<RigidBody3D>(_joint.NodeA);
        _child = _joint.GetNode<RigidBody3D>(_joint.NodeB);
        _bridge = name == "Pedicel";
        _mesh = _bridge ? _parent.GetNode<MeshInstance3D>(name) : _child.GetNode<MeshInstance3D>("Geometry");
        _localPivot = (_bridge ? _child : _parent).ToLocal(_joint.GlobalPosition);
        _amplitude = Mathf.DegToRad(degrees);
    }

    public void Step(float display)
    {
        var other = _bridge ? _child : _parent;
        var frame = _mesh.GlobalTransform.AffineInverse() * other.GlobalTransform;
        _mesh.SetInstanceShaderParameter("local_x", frame.Basis.X);
        _mesh.SetInstanceShaderParameter("local_y", frame.Basis.Y);
        _mesh.SetInstanceShaderParameter("local_z", frame.Basis.Z);
        _mesh.SetInstanceShaderParameter("shift", frame * _localPivot);
        if (_bridge) return;
        // Simulation-only actuation for inspecting the range of the soft mouthparts.
        _joint.Set("angular_spring_x/equilibrium_point", -_amplitude * display);
    }
}
