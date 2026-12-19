using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class UniqueTraitGraphic : MaskableGraphic
    {
        private string trait;
        private bool occupied, shared;
        private int frame;

        public void Configure(string key, bool hasUnit, bool overlap)
        {
            if (trait==key && occupied==hasUnit && shared==overlap) return;
            trait=key;
            occupied=hasUnit;
            shared=overlap;
            SetVerticesDirty();
        }

        private void Update()
        {
            int next=(int)(Time.unscaledTime*6)%12;
            if (next==frame) return;
            frame=next;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            void Box(int x,int y,int w,int h,Color32 tint)
            {
                int start=mesh.currentVertCount;
                mesh.AddVert(new Vector2(x,y),tint,Vector2.zero);
                mesh.AddVert(new Vector2(x,y+h),tint,Vector2.zero);
                mesh.AddVert(new Vector2(x+w,y+h),tint,Vector2.zero);
                mesh.AddVert(new Vector2(x+w,y),tint,Vector2.zero);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }
            void Spark(int x,int y,Color32 tint)
            {
                Box(x-3,y-1,6,2,tint);
                Box(x-1,y-3,2,6,tint);
                Box(x-1,y-1,2,2,Color.white);
            }
            if (trait=="unique-1")
            {
                var deep=new Color32(26,91,163,240);
                var blue=new Color32(40,209,255,255);
                var foam=new Color32(202,255,255,255);
                int y=occupied ? -6 : shared ? -7 : -2;
                int phase=frame%6;
                int width=(shared ? 12 : occupied ? 21 : 16)+phase;
                for(int side=-1;side<=1;side+=2)
                {
                    int x=side*width;
                    if (occupied)
                    {
                        int crest=(phase+(side>0?3:0))%6;
                        Box(x-2,y+2,4,5,deep);
                        Box(x-2,y+4,4,4,blue);
                        Box(x-1,y+7,2,2,foam);
                        Box(x+side*3-1,y+9+crest,3,3,blue);
                        Box(x+side*3-1,y+10+crest,2,2,foam);
                    }
                    Box(x-3,y-2,6,5,deep);
                    Box(x-3,y,6,3,blue);
                    Box(x-2,y+2,4,2,foam);
                    Box(x-side*5-3,y-5,6,4,blue);
                    Box(x-side*5-3,y-3,6,2,foam);
                    Box(x-side*5-3,y+3,6,2,blue);
                }
                Box(8-width,y-7,2*width-16,3,deep);
                Box(8-width,y-5,2*width-16,2,foam);
                Box(8-width,y+5,2*width-16,2,foam);
                if(!occupied)
                {
                    int lift=phase<3 ? phase : 5-phase;
                    Box(-4,y,8,5,deep);
                    Box(-3,y+1,6,5+lift,blue);
                    Box(-1,y+6+lift,2,3,foam);
                    Box(-2,y+3,2,2,Color.white);
                }
                Spark(frame<6 ? -width : width,y+5+phase,foam);
            }
            else if(trait=="unique-2")
            {
                var shadow=new Color32(24,85,75,255);
                var stone=new Color32(46,151,102,255);
                var light=new Color32(138,249,160,255);
                void Rock(int x,int y,int h)
                {
                    Box(x-5,y,10,h-4,shadow);
                    Box(x-3,y+h-4,6,4,shadow);
                    Box(x-3,y+2,6,h-5,stone);
                    Box(x-3,y+3,3,h-6,light);
                    Box(x-1,y+h-4,4,2,light);
                    Box(x-1,y+h-2,3,2,Color.white);
                }
                if(occupied)
                {
                    for(int side=-1;side<=1;side+=2)
                    {
                        Rock(side*23,-9,12);
                        Rock(side*15,-14,8);
                        Box(side*8-3,-15,6,2,light);
                    }
                }
                else
                {
                    int y=shared ? 3 : -6;
                    Rock(-10,y,10);
                    Rock(10,y,10);
                    Rock(0,y,17);
                    Box(-11,y-3,22,2,light);
                }
                int offset=occupied ? 23 : 12;
                Spark(frame<6 ? -offset : offset,(occupied ? 5 : 8)+frame%6,light);
            }
            else if(trait=="unique-3")
            {
                var gold=new Color32(255,207,68,255);
                var dark=new Color32(105,51,44,255);
                int y=frame<6 ? -5 : -4;
                Box(-7,y,14,7,dark);
                Box(-6,y+1,12,5,gold);
                for(int i=-1;i<=1;i++)
                {
                    Box(i*6-2,y+5,4,i==0?6:4,dark);
                    Box(i*6-1,y+4,2,i==0?6:4,gold);
                }
                Box(-2,y+2,4,4,color);
                Box(-1,y+4,2,2,Color.white);
                if(frame<3) Spark(7,y+10,gold);
            }
            else
            {
                Spark(-9,frame%6-2,color);
                Spark(9,6-frame%6,color);
            }
        }
    }
}
