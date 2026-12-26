using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace KelimeZirvesi.World
{
    // One animated mesh for the little alpine guide. Parts share a low-poly sphere grid;
    // the topology never changes, and positions are updated without frame allocations.
    public sealed class SummitScout : MonoBehaviour
    {
        const int Sides = 12, Rows = 8;
        readonly Vector3[] sphere = new Vector3[(Rows+1)*Sides];
        readonly List<Vector3> points = new List<Vector3>(8100), normals = new List<Vector3>(8100);
        readonly List<Color32> colors = new List<Color32>(8100);
        readonly List<int> triangles = new List<int>(45000);
        Mesh mesh;
        Material mat;
        bool first = true;
        string hero;
        public string Hero
        {
            get => hero;
            set {
                if (hero == value) return;
                hero = value;
                mesh.Clear(); triangles.Clear(); first = true;
            }
        }
        float time, climb, walk, cheer, stumble, dance, step, wave;
        Vector3 origin;
        Quaternion rotation;
        float partScale = 1;
        static Color32 RGB(int c) => new Color32((byte)(c>>16),(byte)(c>>8),(byte)c,255);
        static readonly Color32 Ink=RGB(0x162139), Boot=RGB(0x27334c), Skin=RGB(0xffb777),
            Hair=RGB(0x542b27), Cream=RGB(0xfff3cc), Gold=RGB(0xffbc26), Red=RGB(0xf13737),
            Blue=RGB(0x0c8ab6), White=RGB(0xffffff);
        Color32 coat=Red, scarf=Gold, bag=Blue, trim=Ink;

        public void Dress(Color outfit,Color neck,Color pack,Color straps)
        {
            coat=outfit==Color.white ? Red : (Color32)outfit;
            scarf=outfit==Color.white || neck==Color.white ? Gold : (Color32)neck;
            bag=pack==Color.white ? Blue : (Color32)pack;
            trim=straps==Color.white ? Ink : (Color32)straps;
        }

        void Awake()
        {
            mesh=new Mesh {name="Summit Scout"};
            mesh.MarkDynamic();
            gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            mat=new Material(Resources.Load<Shader>("Alpine/SummitScout"));
            var render=gameObject.AddComponent<MeshRenderer>();
            render.sharedMaterial=mat;
            render.shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
            for(int y=0;y<=Rows;y++)
            for(int x=0;x<Sides;x++)
            {
                float a=x*PI*2/Sides, b=(y/(float)Rows-.5f)*PI;
                sphere[y*Sides+x]=new Vector3(Sin(a)*Cos(b),Sin(b),Cos(a)*Cos(b));
            }
        }
        void OnDestroy(){ Destroy(mesh); Destroy(mat); }

        void Part(Color32 c,Vector3 center,Vector3 size,Quaternion turn)
        {
            center *= partScale; size *= partScale;
            int start=points.Count;
            var q=rotation*turn;
            var m=origin+rotation*center;
            var inv=new Vector3(1/size.x,1/size.y,1/size.z);
            foreach(var v in sphere)
            {
                points.Add(m+q*Vector3.Scale(v,size));
                normals.Add(q*Vector3.Scale(v,inv).normalized);
                colors.Add(c);
            }
            if(!first)return;
            for(int y=0;y<Rows;y++)
            for(int x=0;x<Sides;x++)
            {
                int a=start+y*Sides+x,b=start+y*Sides+(x+1)%Sides;
                triangles.Add(a);triangles.Add(b);triangles.Add(a+Sides);
                triangles.Add(b);triangles.Add(b+Sides);triangles.Add(a+Sides);
            }
        }
        void Puff(Color32 c,float x,float y,float z,float w,float h,float d,float roll=0)
            =>Part(c,new Vector3(x,y,z),new Vector3(w,h,d),Quaternion.Euler(0,0,roll));

        void Link(Color32 color,Vector3 a,Vector3 b,float r)
        {
            var delta=b-a;
            Part(color,(a+b)*.5f,new Vector3(r,delta.magnitude*.5f+r*.66f,r),
                Quaternion.FromToRotation(Vector3.up,delta));
        }

        void AnimalHead(bool fox)
        {
            Color32 fur=fox?RGB(0xf77823):White;
            float blink=Clamp01(Abs(Repeat(time,3.35f)-1.7f)*15);
            Puff(fur,0,.035f,.018f,.4f,.36f,.341f);
            for (int side=-1;side<=1;side+=2)
            {
                float s=side;
                float tilt=fox?(-23+6*Sin(time*3+s))*s:0;
                Puff(fox?fur:Ink,.278f*s,.311f,0,.136f,fox?.217f:.141f,.101f,tilt);
                Puff(fox?RGB(0x8c3921):Boot,.278f*s,.33f,.077f,.078f,fox?.14f:.084f,.037f,tilt);
                Puff(Cream,s*.181f,-.089f,.203f,.206f,.142f,.103f,19*s);
                if(!fox) Puff(Ink,s*.151f,.036f,.306f,.112f,.13f,.049f,22*s);
                Puff(fox?Ink:Boot,s*.14f,.043f,.346f,.054f,.012f+.064f*blink,.034f);
                Puff(White,s*.14f-.016f,.068f,.38f,.018f,.001f+.019f*blink,.009f);
                Puff(RGB(0xff9083),s*.23f,-.062f,.31f,.054f,.024f,.014f);
            }
            Puff(Ink,0,-.134f,.327f,.068f,.04f+.018f*cheer,.03f);
            Puff(RGB(0xff7c8b),0,-.154f,.353f,.04f,.022f,.008f);
            Puff(Cream,0,-.073f,.314f,.144f,.081f,.087f);
            Puff(Ink,0,-.028f,.393f,.062f,.042f,.04f);
            Puff(White,-.013f,-.019f,.431f,.015f,.009f,.006f);
            Puff(fox?Blue:Red,0,.295f,.01f,.277f,.128f,.236f);
            Puff(fox?Ink:RGB(0xbf243e),0,.25f,.046f,.296f,.044f,.244f);
            Puff(Gold,0,.27f,.292f,.054f,.051f,.018f);
            Puff(Cream,.019f*Sin(time*5),.445f,0,.077f,.078f,.075f);
        }

        public void Pose(float dt,string action,float height,float x)
        {
            time+=dt;
            float k=1-Exp(-dt*13);
            climb=Lerp(climb,action==Climber.Climb ? 1:0,k);
            walk=Lerp(walk,action==Climber.Walk ? 1:0,k);
            cheer=Lerp(cheer,action==Climber.Cheer ? 1:0,k);
            stumble=Lerp(stumble,action==Climber.Hit || action==Climber.Fall ? 1:0,k);
            dance=Lerp(dance,action==Climber.Dance ? 1:0,k);
            wave=Lerp(wave,action==Climber.Look ? 1:0,k);
            step=height*PI/.365f;
            float stride=x*PI/.43f;
            float breath=Sin(time*3.45f);
            float hop=dance*.115f*Abs(Sin(time*6.5f))+.085f*cheer*Abs(Sin(time*6));
            float bob=.018f*breath+.028f*climb*Cos(step*2)+.035f*walk*Abs(Sin(stride))+hop-.1f*stumble;
            points.Clear();normals.Clear();colors.Clear();
            origin=new Vector3(.03f*Sin(step)*climb,bob,0);
            rotation=Quaternion.identity;
            // Short quilted parka, crossover collar, two shoulder straps and a day pack.
            Puff(Ink,0,.48f,0,.26f,.155f,.205f);
            Puff(coat,0,.704f,0,.29f,.286f,.237f);
            Puff(coat,0,.562f,0,.294f,.114f,.236f);
            Puff(Cream,0,.70f,.235f,.018f,.195f,.017f);
            Puff(Ink,0,.542f,.011f,.299f,.052f,.252f);
            Puff(Gold,0,.54f,.264f,.065f,.05f,.022f);
            Puff(trim,0,.54f,.283f,.035f,.024f,.01f);
            if(hero=="cos_fox")
            {
                float wag=.15f*Sin(time*4);
                var tail=new Vector3(-.48f,.62f+wag,-.25f);
                Link(RGB(0xef6a21),new Vector3(-.13f,.39f,-.2f),tail,.135f);
                Link(Cream,tail,new Vector3(-.56f,.78f+wag,-.22f),.104f);
            }
            Puff(trim,0,.747f,-.218f,.317f,.314f,.16f);
            Puff(bag,0,.758f,-.26f,.282f,.268f,.157f);
            Puff(trim,0,.69f,-.395f,.211f,.122f,.047f);
            Puff(Gold,0,.73f,-.443f,.048f,.05f,.02f);
            Puff(Cream,0,.959f,-.29f,.32f,.081f,.09f);
            for(int side=-1;side<=1;side+=2)
            {
                float s=side;
                Puff(trim,.172f*s,.78f,.15f,.039f,.175f,.044f,9*s);
                Puff(Gold,.168f*s,.737f,.194f,.036f,.032f,.02f);
                float phase=step+(s<0 ? PI:0);
                float reach=Sin(phase), swing=Sin(stride)*s;
                var hip=new Vector3(.127f*s,.47f,0);
                float up=climb*(1+reach)*.147f + walk*Max(0,swing)*.15f;
                var foot=new Vector3(.15f*s,.135f+up-bob+hop,.04f+walk*.205f*swing+climb*.085f);
                var knee=(hip+foot)*.5f + new Vector3(.016f*s,0,.045f+up*.6f);
                Link(Boot,hip,knee,.113f);
                Link(Ink,knee,foot,.098f);
                Puff(Boot,foot.x,foot.y,foot.z,.145f,.135f,.19f);
                Puff(Ink,foot.x,foot.y-.087f,foot.z+.019f,.154f,.055f,.203f);
                Puff(Gold,foot.x,foot.y+.048f,foot.z+.132f,.083f,.025f,.038f);
                var shoulder=new Vector3(.241f*s,.827f,0);
                float greet=s>0 ? wave:0;
                float lift=Max(cheer,Max(dance,greet));
                var glove=new Vector3(s*(.35f+.035f*breath),.511f,.091f-walk*.285f*swing);
                glove=Vector3.Lerp(glove,new Vector3(.316f*s,1.08f-reach*.27f,.283f-.06f*Abs(Cos(phase))),climb);
                glove=Vector3.Lerp(glove,new Vector3(s*(.52f+.085f*Sin(time*10)),1.12f+.09f*Sin(time*8+s),.12f),lift);
                var elbow=(glove+shoulder)*.5f+new Vector3((.064f+.078f*climb)*s,-.062f,-.03f);
                Link(coat,shoulder,elbow,.122f);
                Link(coat,elbow,glove,.111f);
                var cuff=Vector3.Lerp(elbow,glove,.76f);
                Part(Cream,cuff,new Vector3(.113f,.053f,.113f),Quaternion.FromToRotation(Vector3.up,glove-elbow));
                Puff(Ink,glove.x,glove.y,glove.z,.103f,.113f,.103f);
                Puff(Boot,glove.x-.075f*s,glove.y+.024f,glove.z+.042f,.05f,.064f,.049f);
            }
            Puff(scarf,0,.917f,.04f,.322f,.088f,.269f);
            Puff(scarf,-.179f,.798f,.24f,.071f,.17f,.06f,-17+12*breath);
            var end=new Vector3(.43f+.06f*breath,.87f+.06f*Sin(time*4)+.08f*climb,-.16f);
            Link(scarf,new Vector3(.13f,.93f,-.14f),end,.065f);
            Link(scarf,end,new Vector3(.59f,.8f+.09f*Sin(time*4-.7f),-.19f),.055f);
            // Large exposed face, wind-flushed cheeks and pom-pom knit cap.
            partScale=1.14f;
            origin+=new Vector3(0,1.232f,.061f);
            rotation=Quaternion.Euler(-4+5*breath-10*cheer+22*stumble,8*Sin(time*1.44f)-6+6*climb,4*breath+11*dance*Sin(time*6));
            if (hero=="cos_fox" || hero=="cos_panda") AnimalHead(hero=="cos_fox");
            else
            {
            Puff(Hair,0,.04f,-.01f,.375f,.344f,.324f);
            Puff(Skin,0,-.027f,.09f,.35f,.294f,.292f);
            float blink=Clamp01(Abs(Repeat(time,3.35f)-1.7f)*15);
            for(int side=-1;side<=1;side+=2)
            {
                float s=side;
                Puff(Skin,s*.34f,-.025f,.04f,.067f,.08f,.054f);
                Puff(Hair,s*.287f,.087f,.196f,.072f,.13f,.08f,14*s);
                Puff(Ink,s*.14f,-.022f,.357f,.052f,.009f+.065f*blink,.031f);
                Puff(RGB(0x88502c),s*.14f,-.052f,.381f,.032f,.021f*blink+.001f,.007f);
                Puff(White,s*.14f-.012f,.002f,.386f,.019f,.001f+.018f*blink,.008f);
                Puff(RGB(0xff7865),s*.218f,-.1f,.303f,.062f,.033f,.026f);
                Puff(Hair,s*.142f,.067f,.343f,.064f,.016f,.018f,9*s);
            }
            Puff(Hair,-.07f,.137f,.304f,.165f,.06f,.066f,19);
            Puff(Ink,0,-.136f,.357f,.082f,.043f+.013f*cheer,.016f);
            Puff(RGB(0xff6b73),0,-.159f,.37f,.045f,.015f,.005f);
            Puff(Skin,0,-.104f,.366f,.083f,.024f,.019f);
            Puff(Red,0,.222f,0,.402f,.26f,.372f);
            Puff(Red,0,.167f,0,.433f,.098f,.407f);
            Puff(RGB(0xc02438),0,.162f,0,.438f,.074f,.413f);
            Puff(Cream,0,.129f,0,.432f,.015f,.409f);
            // Snow goggles perched on the knitted brim.
            Puff(Ink,0,.212f,.046f,.445f,.049f,.399f);
            for(int side=-1;side<=1;side+=2)
            {
                Puff(Ink,.135f*side,.215f,.411f,.145f,.104f,.047f,6*side);
                Puff(RGB(0x41ceef),.135f*side,.218f,.444f,.116f,.074f,.031f,6*side);
                Puff(RGB(0x2376ae),.135f*side,.193f,.459f,.093f,.037f,.016f,6*side);
                Puff(White,.135f*side+.029f,.246f,.475f,.029f,.014f,.008f,23);
            }
            Puff(Cream,.03f*Sin(time*5)+.047f*climb*Sin(step),.48f+.014f*breath,0,.126f,.121f,.128f);
            }
            partScale=1;
            mesh.SetVertices(points);
            mesh.SetNormals(normals);
            mesh.SetColors(colors);
            if(first)
            {
                mesh.SetTriangles(triangles,0);
                mesh.bounds=new Bounds(Vector3.up,Vector3.one*2.5f);
                first=false;
            }
        }
    }
}