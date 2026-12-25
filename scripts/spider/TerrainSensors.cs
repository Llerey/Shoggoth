using Godot;
using System;
using System.Linq;

public partial class TerrainSensors : Node3D
{
	private FirmwareLoader _firmware;
	private readonly LegDrive[] _legs = new LegDrive[8];
	private readonly RigidBody3D[] _feet = new RigidBody3D[8];
	private RigidBody3D _imu;
	private Node3D _lens;
	private Vector3 _lastVelocity;
	private SensorFrame _frame;
	private double _sampleTime;
	public void DriveLeg(int leg,float posture,float sweep) => _legs[leg].Step(posture,sweep);
	public float KneeSide(int i) => _legs[i].KneeSide;
	public float HipDegrees(int i) => _legs[i].HipDegrees;
	public float SideDegrees(int i) => _legs[i].SideDegrees;
	public void FoldLeg(int i,float amount) => _legs[i].Fold(amount);
	public void RaiseLeg(int i,float yaw) => _legs[i].Raise(yaw);
	private float _tuck;
	public void PointKnee(int leg,Vector2 degrees) => _legs[leg].Step(.31f,0,degrees);
	public float ActiveDrives => _legs.Sum(l=>l.Active);
	public float EstimatedWatts => Piezo.InputW(ActiveDrives,10000);
	public float MechanicalBoundW => _legs.Sum(l=>l.MechanicalBoundW);
	public float HipLimit(int leg) => _legs[leg].HipLimit;
	public int Mode { get; private set; }
	public int ActiveNeurons { get; private set; }
	public float AnkleDegrees(int leg) => _legs[leg].AnkleDegrees;
	public int RangeMm => _frame.RangeMm;
	public Vector3 Gyro => _frame.Gyro;
	public Vector3 Acceleration => _frame.Acceleration;
	public float RelativeMotion { get; private set; }

	public override void _EnterTree() =>
		_firmware = new FirmwareLoader("res://.godot/native/libspider.so");

	public override void _ExitTree() => _firmware.Dispose();

	public override void _Ready()
	{
		_imu = GetNode<RigidBody3D>("../GY521");
		_lens = GetNode<Node3D>("../VL53L0X/OpticalCenter");
		_lastVelocity = _imu.LinearVelocity;
		for (int leg = 0; leg < _legs.Length; leg++)
		{
			var id = $"{(leg % 2 == 0 ? "L" : "R")}{leg / 2 + 1}";
			_legs[leg] = new LegDrive(GetParent<Node3D>(), id);
			_feet[leg] = GetNode<RigidBody3D>($"../{id}Tarsus");
		}
	}

	// Nine optical samples yield one range. The controller never sees the rays.
	private int MeasureRange()
	{
		var space = GetWorld3D().DirectSpaceState;
		Vector3 origin = _lens.GlobalPosition;
		using var query = PhysicsRayQueryParameters3D.Create(origin, origin + _lens.GlobalBasis.Z, 1);
		Span<int> samples = stackalloc int[9];
		for (int i = 0; i < samples.Length; i++)
		{
			float theta = Mathf.Tau*i/8;
			var offset = new Vector3(Mathf.Cos(theta), Mathf.Sin(theta), 0);
			var direction = Vector3.Back + (i == 8 ? 0 : 0.18f) * offset;
			query.To = origin + _lens.GlobalBasis * direction.Normalized() * 1.2f;
			using var hit = space.IntersectRay(query);
			samples[i] = hit.Count == 0 ? 0 :
				Mathf.RoundToInt(origin.DistanceTo(hit["position"].AsVector3()) * 1000);
		}
		samples.Sort();
		return samples[4] >= 30 ? samples[4] : 0;
	}

	public override void _PhysicsProcess(double delta)
	{
		float dt = (float)delta;
		byte stimulus = 0;
		bool extend = Input.IsPhysicalKeyPressed(Key.Shift);
		bool flex = Input.IsPhysicalKeyPressed(Key.Ctrl);
		_frame.Contacts = 0;
		for (int leg = 0; leg < _legs.Length; leg++)
		{
			if (Input.IsPhysicalKeyPressed(Key.Key1 + leg)) stimulus |= (byte)(1 << leg);
			if (_feet[leg].GetContactCount() > 0) _frame.Contacts |= 1u << leg;
		}
		var local = _imu.GlobalBasis.Inverse();
		var force = (_imu.LinearVelocity - _lastVelocity) / dt - _imu.GetGravity();
		_lastVelocity = _imu.LinearVelocity;
		float alpha = 1 - Mathf.Exp(-dt / 0.03f);
		_frame.Gyro = _frame.Gyro.Lerp(local * _imu.AngularVelocity, alpha);
		_frame.Acceleration = _frame.Acceleration.Lerp(local * force, alpha);
		_sampleTime += delta;
		if (_sampleTime >= 1.0/30)
		{
			_sampleTime %= 1.0/30;
			_frame.RangeMm = MeasureRange();
		}
		bool tucked=Input.IsPhysicalKeyPressed(Key.C) || GetNode<Node3D>("../Base").GlobalBasis.Y.Y < -.65f;
		_tuck=Mathf.MoveToward(_tuck,tucked?1:0,dt*1.25f);
		if (_tuck>0 || Input.IsPhysicalKeyPressed(Key.V))
		{
			Mode=5;
			for (int i=0;i<8;i++)
				if (_tuck>0) FoldLeg(i,_tuck);
				else if (i<2) RaiseLeg(i,0);
				else DriveLeg(i,.31f,0);
			return;
		}
		if ((extend || flex) && stimulus != 0)
		{
			// Hold the other seven legs at the nominal stance.
			int selected = System.Numerics.BitOperations.TrailingZeroCount((uint)stimulus);
			Mode = 5;
			for (int i=0;i<8;i++)
				if(i==selected) PointKnee(i,new Vector2(extend?180:45,0));
				else DriveLeg(i,.31f,0);
			return;
		}
		var output = _firmware.Think(_frame, stimulus, dt);
		ActiveNeurons = output.Active;
		Mode = output.Mode;
		RelativeMotion = output.Motion;
		for (int i = 0; i < _legs.Length; i++)
			DriveLeg(i, output.Pulls[i], output.Yaw[i]);
	}
}
