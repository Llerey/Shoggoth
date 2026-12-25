using Godot;

public partial class InspectionCamera : Camera3D
{
    private Spider _spider;
    private readonly Setae _setae = new();
    private RigidBody3D _base, _abdomen;
    private TerrainSensors _sensors;
    private readonly Label _readout = new() { Position = new Vector2(18, 15), Visible = false };
    private readonly RigidBody3D[] _feet = new RigidBody3D[8];
    private static readonly string[] LegIds = ["L1","R1","L2","R2","L3","R3","L4","R4"];
    private double _elapsed;
    private bool _inside;
    private readonly DirectionalLight3D _workLight = new() { LightEnergy = 1.15f };
    private void ShowAssembly(bool inside)
    {
        _inside = inside;
        _spider.GetNode<MeshInstance3D>("Lid/Lid").Visible = !inside;
        _spider.GetNode<MeshInstance3D>("AbdomenLid/Geometry").Visible = !inside;
        foreach (var id in LegIds)
            foreach (var part in new[]{"Femur","Tibia","Tarsus"})
                _spider.GetNode<MeshInstance3D>(id+part+"/Geometry").Visible = !inside;
    }
    private float _distance;
    private Vector3 Center => _base.GlobalPosition + Vector3.Up * 0.024f;

    public override void _Ready()
    {
        _spider = GetNode<Spider>("../Spider");
        _base = _spider.GetNode<RigidBody3D>("Base");
        _abdomen = _spider.GetNode<RigidBody3D>("Abdomen");
        _sensors = _spider.GetNode<TerrainSensors>("TerrainSensors");
        for (int i = 0; i < 8; i++)
            _feet[i] = _spider.GetNode<RigidBody3D>(LegIds[i]+"Tarsus");
        AddChild(_readout);
        _readout.AddThemeConstantOverride("outline_size", 5);
        AddChild(_workLight);
        _workLight.RotationDegrees = new Vector3(-28, -32, 0);
        _workLight.ShadowEnabled = true;
        _workLight.DirectionalShadowMaxDistance = 0.8f;
        GetViewport().Msaa3D = Viewport.Msaa.Msaa4X;
        ShowAssembly(false);
        _distance = GlobalPosition.DistanceTo(Center);
        LookAt(Center);
    }

    public override void _Process(double delta)
    {
        GlobalPosition = Center + GlobalBasis.Z * _distance;
        _elapsed += delta;
        if (!_readout.Visible || _elapsed < 0.1) return;
        _elapsed = 0;
        static string Contact(RigidBody3D body) => body.GetContactCount() > 0 ? "касается пола" : "над полом";
        var text = new System.Text.StringBuilder();
        text.AppendLine($"Масса   {_spider.TotalGrams:F2} г");
        text.AppendLine("T   поза    H   ворс    C   поджать    V   поднять передние");
        text.AppendLine($"Головогрудь   {Contact(_base)}");
        text.AppendLine($"Брюшко   {Contact(_abdomen)}");
        text.AppendLine($"Гипотеза   прижим {_spider.PreloadN:F1} Н    активны {_sensors.ActiveDrives} / 24");
        text.AppendLine($"Расчёт питания {_sensors.EstimatedWatts:F2} Вт    Rm = 10 кОм");
        text.AppendLine(_sensors.Mode switch { 1 => "Исследует", 2 => "Прощупывает опору", 3 => "Меняет направление", 4 => "Обходит препятствие", 5 => "Проверка привода", _ => "Оценивает опору" });
        text.AppendLine($"Активные нейроны   {_sensors.ActiveNeurons} / 302");
        text.AppendLine($"Гироскоп   {_sensors.Gyro.Length() * 180 / Mathf.Pi:F1} °/с");
        text.AppendLine($"Акселерометр   {_sensors.Acceleration.Length():F2} м/с²");
        var range = _sensors.RangeMm == 0 ? "нет сигнала" : $"{_sensors.RangeMm} мм";
        var motion = _sensors.RelativeMotion switch { > 0 => "ближе", < 0 => "дальше", _ => "" };
        text.AppendLine($"Дальномер   {range}   {motion}");
        text.AppendLine("Shift + 1–8   распрямить    Ctrl + 1–8   согнуть");
        for (int i = 0; i < 8; i++)
        {
            var support = _feet[i].GetContactCount() > 0 ? "контакт" : "в воздухе";
            text.AppendLine($"{i+1}   {LegIds[i]}    {_sensors.HipLimit(i):F2} мН·м    стопа {_sensors.AnkleDegrees(i):F1}°    {support}");
        }
        _readout.Text = text.ToString();
    }

    public override void _UnhandledInput(InputEvent input)
    {
        if (input is InputEventKey { Pressed: true, Echo: false } key)
        {
            if (key.PhysicalKeycode == Key.F1) _readout.Visible = !_readout.Visible;
            if (key.PhysicalKeycode == Key.H) _setae.Toggle(_spider);
        }
        if (input is InputEventKey { Pressed: true, Echo: false, PhysicalKeycode: Key.Space })
            ShowAssembly(!_inside);

        if (input is InputEventMouseMotion motion && motion.ButtonMask.HasFlag(MouseButtonMask.Right))
        {
            var rot = Rotation;
            rot.Y -= motion.Relative.X * 0.006f;
            rot.X = Mathf.Clamp(rot.X - motion.Relative.Y * 0.006f, -1.56f, 0f);
            Rotation = rot;
        }
        if (input is InputEventMouseButton { Pressed: true } button)
        {
            if (button.ButtonIndex == MouseButton.WheelUp) _distance *= 0.88f;
            if (button.ButtonIndex == MouseButton.WheelDown) _distance /= 0.88f;
            _distance = Mathf.Clamp(_distance, 0.075f, 0.55f);
        }
        GlobalPosition = Center + GlobalBasis.Z * _distance;
    }
}
