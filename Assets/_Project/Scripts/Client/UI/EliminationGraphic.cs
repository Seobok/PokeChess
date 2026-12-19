using UnityEngine;

namespace PokeChess.Client.UI
{
    // Logical pixels from the top left. Each button has its own mesh for pointer feedback.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class EliminationGraphic : UnityEngine.UI.MaskableGraphic
    {
        internal enum Part { Frame, Leave, Watch }
        internal Part Shape;
        internal static readonly Color32 Ink = new Color32(9, 20, 49, 255);

        protected override void OnPopulateMesh(UnityEngine.UI.VertexHelper mesh)
        {
            mesh.Clear();
            var rect = rectTransform.rect;
            void Strip(float x, float y, float w, float h, Color a, Color b)
            {
                int i = mesh.currentVertCount;
                float l = rect.xMin + x, t = rect.yMax - y;
                mesh.AddVert(new Vector2(l,t),a,Vector2.zero);
                mesh.AddVert(new Vector2(l+w,t),a,Vector2.zero);
                mesh.AddVert(new Vector2(l+w,t-h),b,Vector2.zero);
                mesh.AddVert(new Vector2(l,t-h),b,Vector2.zero);
                mesh.AddTriangle(i,i+1,i+2);
                mesh.AddTriangle(i,i+2,i+3);
            }

            void Box(int x,int y,int w,int h,Color top,int step,Color? bottom=null)
            {
                Color end=bottom??top;
                void Band(int dy,int height,int inset) =>
                    Strip(x+inset,y+dy,w-2*inset,height,Color.Lerp(top,end,(float)dy/h),
                        Color.Lerp(top,end,(float)(dy+height)/h));
                Band(0,step,step*2);
                Band(step,step,step);
                Band(step*2,h-step*4,0);
                Band(h-step*2,step,step);
                Band(h-step,step,step*2);
            }

            Color ice = new Color32(216,235,255,255);
            if (Shape == Part.Frame)
            {
                Box(0,48,720,372,Ink,10);
                Box(6,54,708,357,Color.white,8);
                Box(13,61,694,343,new Color32(144,173,205,255),6);
                Box(17,65,686,335,new Color32(255,252,244,255),5);
                // Folded ribbon ends, mirrored about the centre of the card.
                for (int side=0;side<2;side++)
                {
                    int x=side==0?54:582;
                    for (int i=0;i<16;i++)
                    {
                        int cut=Mathf.Min(i,15-i)*3;
                        int left=x+(side==0?cut:0);
                        Strip(left,26+i*5,84-cut,5,Ink,Ink);
                        if (i==0 || i==15) continue;
                        Strip(left+5,26+i*5,74-cut,5,ice,ice);
                        if (i==1 || i==14) continue;
                        Color navy=new Color32(28,51,96,255);
                        Strip(left+9,26+i*5,66-cut,5,navy,navy);
                    }
                }
                Box(106,0,508,98,Ink,9);
                Box(111,5,498,86,ice,7);
                Box(115,9,490,78,new Color32(17,35,74,255),6,Ink);
                return;
            }

            bool watch=Shape==Part.Watch;
            Box(0,0,300,92,Ink,6);
            Box(5,5,290,80,watch?new Color32(0,47,151,255):new Color32(122,145,179,255),5);
            Box(5,5,290,72,watch?ice:Color.white,5);
            Box(9,10,282,65,watch?new Color32(36,122,255,255):Color.white,4,
                watch?new Color32(3,67,205,255):new Color32(217,225,240,255));

            // Eye and exit glyphs on a three-pixel grid.
            string[] glyph=watch?Eye:Door;
            int start=watch?26:49;
            for (int y=0;y<glyph.Length;y++)
                for (int x=0;x<glyph[y].Length;x++)
                    if (glyph[y][x]=='#')
                        Strip(start+x*3,22+y*3,3,3,watch?Color.white:Ink,watch?Color.white:Ink);
        }

        private static readonly string[] Eye = {
            "..................","......######......","....##########....",
            "...####....####...","..###........###..",".###...####...###.",
            "###...######...###","###...######...###",".###...####...###.",
            "..###........###..","...####....####...","....##########....",
            "......######......",".................."
        };
        private static readonly string[] Door = {
            "##########.........","##########.........","##......##.........",
            "##......##....##...","##......##.....##..","##......##......##.",
            "##...##.##.########","##...##.##.########","##......##......##.",
            "##......##.....##..","##......##....##...","##......##.........",
            "##########.........","##########........."
        };
    }
}
