using Godot;
using System;
using System.Collections.Generic;

// Inspection overlay only. Sample the final manufactured surfaces in local space.
public sealed class Setae
{
    private readonly RandomNumberGenerator _rng = new() { Seed = 917 };
    private readonly StandardMaterial3D _pile = new() {
        VertexColorUseAsAlbedo = true, VertexColorIsSrgb = true,
        CullMode = BaseMaterial3D.CullModeEnum.Disabled, Roughness = .82f
    };
    private readonly List<MeshInstance3D> _layers = new();
    private bool _visible;

    public void Toggle(Spider spider)
    {
        if (_layers.Count == 0)
        {
            foreach (var node in spider.GetChildren())
            {
                if (node is not RigidBody3D body) continue;
                var name = body.Name.ToString();
                bool head = name is "Base" or "Lid";
                bool abdomen = name is "Abdomen" or "AbdomenLid";
                bool jaw = name.EndsWith("Chelicera");
                bool palp = name.Contains("Palp");
                if (!head && !abdomen && !jaw && !palp && !name.EndsWith("Femur")
                    && !name.EndsWith("Tibia") && !name.EndsWith("Tarsus")) continue;
                var source = body.GetNode<MeshInstance3D>(name == "Lid" ? "Lid" : "Geometry");
                Sample(source, body.CenterOfMass.Normalized(), head, abdomen, jaw, palp);
            }
        }
        _visible = !_visible;
        foreach (var layer in _layers) layer.Visible = _visible;
    }

    private void Sample(MeshInstance3D source, Vector3 axis, bool head, bool abdomen, bool jaw, bool palp)
    {
        var arrays = source.Mesh.SurfaceGetArrays(0);
        var v = arrays[(int)Mesh.ArrayType.Vertex].AsVector3Array();
        var c = arrays[(int)Mesh.ArrayType.Color].AsColorArray();
        var ids = arrays[(int)Mesh.ArrayType.Index].AsInt32Array();
        var pos = new List<Vector3>();
        var normal = new List<Vector3>();
        var tint = new List<Color>();
        bool shell = head || abdomen;
        var center = new Vector3(0, abdomen ? .031f : .03f, abdomen ? -.043f : .011f);
        for (int i=0; i<ids.Length; i+=3)
        {
            int a=ids[i], b=ids[i+1], d=ids[i+2];
            var ab=v[b]-v[a];
            var ad=v[d]-v[a];
            var cross=ad.Cross(ab);
            var n=cross.Normalized();
            var mid=(v[a]+v[b]+v[d])/3;
            if (shell)
            {
                if ((mid-center).Dot(n)<.014f || mid.Y<.013f || Mathf.Abs(mid.Y-.03f)<.001f) continue;
                if (head && mid.Z>.031f && Mathf.Abs(mid.X)<.008f && mid.Y>.042f) continue;
                if (abdomen && (mid-center).Cross(Vector3.Up).Length()<.004f) continue;
            }
            else if (Mathf.Abs(n.Dot(axis))>.82f || mid.Length()<.0015f) continue;
            var flow = head && mid.Z>.023f ? Vector3.Down : shell ? Vector3.Forward + Vector3.Down*.42f : jaw ? Vector3.Down : axis;
            var tangent = flow.Slide(n).Normalized();
            int count=(int)(cross.Length()*(jaw || palp ? 9e6f : 5e6f)+_rng.Randf());
            for (int k=0;k<count;k++)
            {
                float u=_rng.Randf(), w=_rng.Randf();
                if (u+w>1) { u=1-u; w=1-w; }
                var root=v[a]+ab*u+ad*w;
                if (head && root.Z>.032f && Mathf.Abs(root.X)<.005f && Mathf.Abs(root.Y-.0404f)<.0028f) continue;
                bool guard=_rng.Randf()<.07f;
                var strand=(tangent+n*_rng.RandfRange(.24f,.85f)+n.Cross(tangent)*_rng.RandfRange(-.3f,.3f)).Normalized();
                var side=strand.Cross(n).Normalized()*_rng.RandfRange(.000022f,.000058f);
                float length=_rng.RandfRange(.00065f,.0022f)*(guard?1.9f:1)*(jaw || palp ? .72f : 1);
                if (head && root.Z>.024f) length*=.55f;
                var color=(c[a]*(1-u-w)+c[b]*u+c[d]*w)*_rng.RandfRange(.72f,1.4f);
                pos.Add(root-side);
                pos.Add(root+side);
                pos.Add(root+strand*length);
                for(int j=0;j<3;j++)
                {
                    normal.Add(n);
                    tint.Add(j==2?color.Lightened(.08f):color);
                }
            }
        }
        if (pos.Count==0) return;
        var data=new Godot.Collections.Array();
        data.Resize((int)Mesh.ArrayType.Max);
        data[(int)Mesh.ArrayType.Vertex]=pos.ToArray();
        data[(int)Mesh.ArrayType.Normal]=normal.ToArray();
        data[(int)Mesh.ArrayType.Color]=tint.ToArray();
        var mesh=new ArrayMesh();
        mesh.AddSurfaceFromArrays(Mesh.PrimitiveType.Triangles,data);
        var layer=new MeshInstance3D {Name="Setae",Mesh=mesh,MaterialOverride=_pile};
        source.AddChild(layer);
        _layers.Add(layer);
    }
}
