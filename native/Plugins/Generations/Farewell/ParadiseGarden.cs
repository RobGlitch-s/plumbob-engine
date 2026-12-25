using System.Numerics;
using SimsNative.Plugins;

namespace Local.Generations;

internal sealed class ParadiseGarden(IPluginContext context)
{
    private const float Across = 7, Deep = 3.9f, Steps = 8;
    private static readonly Vector3 LightSand=new(0xdc,0xd2,0xaa), DarkSand=new(0xbd,0xb3,0x8b);
    private static PluginMesh? model;
    private readonly Dictionary<float, PluginMesh> behind = [];
    private readonly Dictionary<float, (int Stage, PluginMesh Mesh, Vector2 Center)> seen = [];

    internal (PluginMesh Mesh, Vector2 Center) Seen(float lean, Func<IReadOnlyList<PluginVertex>, List<PluginVertex>> cut, int stage)
    {
        if (seen.TryGetValue(lean, out var last) && last.Stage == stage) return (last.Mesh, last.Center);
        model ??= Build();
        if (!behind.TryGetValue(lean, out var whole))
            behind[lean] = whole = model with
            {
                Vertices = [.. ParadiseDoor.Aperture(Array.ConvertAll(model.Vertices, v => v with
                {
                    At = v.At with { X = -lean * v.At.X }, Normal = v.Normal with { X = -lean * v.Normal.X }
                }), 0, lean)]
            };
        var mesh = stage == ParadiseDoor.Open ? whole : whole with { Vertices = [.. cut(whole.Vertices)] };
        var center = Vector2.Zero;
        foreach (var v in mesh.Vertices) center += new Vector2(v.At.X, v.At.Z);
        seen[lean] = (stage, mesh, center /= Math.Max(1, mesh.Vertices.Length));
        return (mesh, center);
    }

    internal static Vector2 Lap(PluginVertex v, float time)
    {
        float x = v.At.X, d = -v.At.Z;
        var wet = Math.Clamp((d - .92f) / .42f, 0, 1);
        if (wet == 0) return v.Uv;
        wet *= wet * (3 - 2 * wet);
        time = MathF.Floor(time * Steps) / Steps;
        var tide = .024f * MathF.Sin(1.3f * time + .9f * x);
        var roll = .010f * MathF.Sin(11 * d + 1.8f * time + 2.2f * x) + .005f * MathF.Sin(23 * d + 2.6f * time - 5 * x);
        var sway = .006f * MathF.Sin(9 * d - 1.4f * time + 4 * x);
        return new(v.Uv.X + wet * sway / Across, Math.Clamp(v.Uv.Y + wet * (tide + roll) / Deep, 0, .998f));
    }

    private static uint Grain(uint x,uint y,uint salt)
    {
        uint value=x*0x8da6b343u ^ y*0xd8163841u ^ salt*0xcb1ab31fu;
        value=(value^(value>>16))*0x7feb352du;
        value=(value^(value>>15))*0x846ca68bu;
        return value^(value>>16);
    }

    private static Vector3 Sand(uint x,uint y)
    {
        int shade=(x+y)%2==0?0:(x%4==1 || x%4==2?-8:-6);
        for(uint i=0;i<4;i++)
        {
            if ((Grain(x,y+i,1)&0xffffff)>=16777216*(1-Math.Exp(-1200d/4096))) continue;
            uint r=Grain(x,y+i,2);
            if(i>=4-r%2)continue;
            shade=30+((r&65536)==0?1:-1)*(int)((r>>8)%31);
            break;
        }
        return Vector3.Lerp(LightSand,DarkSand,shade/128f);
    }

    private static Func<float, float, Vector3> Tile(IPluginContext context, ushort id)
    {
        var image = context.ReadGameFloor(id);
        return (x, d) =>
        {
            float u = x - MathF.Floor(x), v = d - MathF.Floor(d);
            var col = (int)((.5f + .485f * (u - v)) * image.Width);
            var row = (int)((.015f + .485f * (u + v)) * image.Height);
            var at = (row * image.Width + col) * 4;
            return new(image.Rgba[at], image.Rgba[at + 1], image.Rgba[at + 2]);
        };
    }

    private PluginMesh Build()
    {
        const int width=1024, rows=512;
        var texture=new byte[width*rows*4];
        var triangles=new List<PluginVertex>();
        var random=new Random(1729);
        float R() => random.NextSingle();
        void Tri(PluginVertex a,PluginVertex b,PluginVertex c)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }
        void Quad(PluginVertex a,PluginVertex b,PluginVertex c,PluginVertex d)
        {
            Tri(a,b,c); Tri(c,d,a);
        }
        void Patch(int w,int h,Func<float,float,PluginVertex> point)
        {
            var row=new PluginVertex[w+1];
            for(int j=0;j<=h;j++)
            {
                PluginVertex left=default;
                for(int i=0;i<=w;i++)
                {
                    var v=point((float)i/w,(float)j/h);
                    if(i>0 && j>0) Quad(left,row[i],v,row[i-1]);
                    left=row[i];
                    row[i]=v;
                }
            }
        }

        var paving=Tile(context,19);
        var water=Tile(context,0x80f);
        float Shore(float x) => 1.38f+.082f*MathF.Sin(5*x)+.028f*MathF.Sin(21*x);

        for(int j=0;j<rows;j++)
        for(int i=0;i<width;i++)
        {
            float x=((i+.5f)/width-.5f)*Across,d=(j+.5f)/rows*Deep;
            float wave=d-Shore(x),edge=Math.Abs(x)-.82f;
            var color=Sand((uint)i,(uint)j);
            if(wave>-.16f)
            {
                color*=1-.17f*Math.Clamp(1+wave/.16f,0,1);
                var sea=water(x*1.35f,d*1.35f);
                sea=sea*new Vector3(.84f,1.35f,1.27f)+new Vector3(8,78,67)*MathF.Exp(-1.6f*MathF.Max(0,wave));
                color=Vector3.Lerp(color,sea,Math.Clamp(wave*5+.42f,0,1));
                var foam=Math.Clamp(1-Math.Abs(wave+.012f*MathF.Sin(x*74))/.06f,0,1);
                color=Vector3.Lerp(color,new(252,252,239),foam*(.45f+.55f*R()));
            }
            if(edge<0 && d<.82f)
            {
                float u=(x+.82f)/.41f,v=d/.41f;
                color=paving(.06f+.88f*(u%1),.06f+.88f*(v%1))*(.97f+.06f*MathF.Sin(3*MathF.Floor(u)+7*MathF.Floor(v)));
            }
            color*=1-.38f*MathF.Exp(-5*d);
            int at=(j*width+i)*4;
            for(int c=0;c<3;c++)texture[at+c]=(byte)Math.Clamp(color[c]+.5f,0,255);
            texture[at+3]=255;
        }
        Patch(112,72,(u,v)=>{
            float x=(u-.5f)*Across,d=Deep*v;
            float y=Math.Clamp((d-Shore(x))*6,0,1)*(.014f*MathF.Sin(41*d+3*x)-.012f);
            return new PluginVertex(new(x,y,-d),new(u,.002f+.996f*v),Vector3.UnitY);
        });
        return new(new(width,rows,texture),triangles.ToArray());
    }
}
