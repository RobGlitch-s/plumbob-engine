using System.Numerics;
using SimsEngine.Formats;
using SimsEngine.World;
using MeshPart = SimsSimulation.AvatarSceneGeometry.Part;
using Vertex = SimsSimulation.SceneExporter.Vertex;

namespace SimsSimulation;

internal static class ParadiseGarden
{
    private static MeshPart? model;
    internal static MeshPart For(string game) => model ??= Build(game);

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
        var a=TerrainColors.LightBrown[1];
        var b=TerrainColors.DarkBrown[1];
        return Vector3.Lerp(new(a.R,a.G,a.B),new(b.R,b.G,b.B),shade/128f);
    }

    private static MeshPart Build(string game)
    {
        const int width=1024, rows=512;
        var texture=new byte[width*rows*4];
        var triangles=new List<Vertex>();
        var random=new Random(1729);
        float R() => random.NextSingle();
        void Tri(Vertex a,Vertex b,Vertex c)
        {
            triangles.Add(a); triangles.Add(b); triangles.Add(c);
        }
        void Quad(Vertex a,Vertex b,Vertex c,Vertex d)
        {
            Tri(a,b,c); Tri(c,d,a);
        }
        void Patch(int w,int h,Func<float,float,Vertex> point)
        {
            var row=new Vertex[w+1];
            for(int j=0;j<=h;j++)
            {
                Vertex left=default;
                for(int i=0;i<=w;i++)
                {
                    var v=point((float)i/w,(float)j/h);
                    if(i>0 && j>0) Quad(left,row[i],v,row[i-1]);
                    left=row[i];
                    row[i]=v;
                }
            }
        }

        var floors=FloorCatalog.TryOpenCoreIff(game,"floors.iff") ?? throw new FileNotFoundException("GameData/floors.iff");
        Func<float,float,Vector3> Tile(ushort id)
        {
            var sprite=DepthSprite.Read(floors,floors.Find(ResourceType.Spr2,id) ?? throw new InvalidDataException($"Missing floor {id}"));
            var frame=sprite.Frames[0];
            var palette=SceneExporter.PaletteFor(floors,sprite.PaletteId) ?? throw new InvalidDataException($"Missing palette for floor {id}");
            return (x,d)=>{
                float u=x-MathF.Floor(x),v=d-MathF.Floor(d);
                int col=(int)((.5f+.485f*(u-v))*frame.Width);
                int row=(int)((.015f+.485f*(u+v))*frame.Height);
                var c=palette[frame.Indices[row*frame.Width+col]];
                return new(c.Red,c.Green,c.Blue);
            };
        }
        var paving=Tile(19);
        var water=Tile(0x80f);
        float Shore(float x) => 1.38f+.082f*MathF.Sin(5*x)+.028f*MathF.Sin(21*x);

        for(int j=0;j<rows;j++)
        for(int i=0;i<width;i++)
        {
            float x=(i+.5f)/width*7-3.5f,d=(j+.5f)/rows*3.9f;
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
            float x=7*u-3.5f,d=3.9f*v;
            float y=Math.Clamp((d-Shore(x))*6,0,1)*(.014f*MathF.Sin(41*d+3*x)-.012f);
            return new Vertex(x,y,-d,u,.002f+.996f*v,0,1,0);
        });
        return new(texture,"paradise-garden","rgba",width,rows,triangles.ToArray());
    }
}
