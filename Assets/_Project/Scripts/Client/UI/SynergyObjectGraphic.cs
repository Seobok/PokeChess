using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    // Small, point-aligned sprites on the same two-pixel grid as the board dock.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class SynergyObjectGraphic : MaskableGraphic
    {
        private static readonly Color32[] Metals = {
            new Color32(183,117,66,255), new Color32(255,146,77,255),
            new Color32(211,237,255,255), new Color32(255,211,49,255),
            new Color32(220,141,255,255), new Color32(255,240,126,255)
        };
        private static readonly Color32[] Liquid = {
            new Color32(178,150,227,255),new Color32(175,96,240,255),
            new Color32(145,45,218,255),new Color32(221,46,255,255)
        };
        private static readonly Color32 Ink = new Color32(30,21,50,255);
        private bool flask, dormant, open;
        private int grade = -1, fill, shine;
        internal void Set(bool isFlask, int stage, int level, bool inactive, bool opened, int glint)
        {
            if (grade == stage && flask == isFlask && fill == level && dormant == inactive && open == opened && shine == glint) return;
            flask = isFlask; grade = stage; fill = level; dormant = inactive; open = opened; shine = glint;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper m)
        {
            m.Clear();
            if (grade < 0) return;
            void Box(int x, int y, int w, int h, Color32 color)
            {
                if (dormant) color = Color.Lerp(color, new Color32(89,91,111,255), .55f);
                int k = m.currentVertCount;
                float l = x*2-20, r = l+w*2, b = y*2-18, t = b+h*2;
                m.AddVert(new Vector3(l,b),color,Vector2.zero);
                m.AddVert(new Vector3(l,t),color,Vector2.zero);
                m.AddVert(new Vector3(r,t),color,Vector2.zero);
                m.AddVert(new Vector3(r,b),color,Vector2.zero);
                m.AddTriangle(k,k+1,k+2); m.AddTriangle(k,k+2,k+3);
            }
            Box(3,0,14,2,new Color32(0,0,0,85));
            if (flask)
            {
                var glass = new Color32(196,235,255,255);
                Box(6,15,8,3,Ink); Box(7,10,6,5,Ink);
                Box(7,16,6,1,glass); Box(8,10,4,5,glass);
                Box(6,18,8,1,Ink); Box(8,17,4,2,new Color32(208,132,71,255));
                int surface = 3 + fill;
                for (int y=1;y<=11;y++)
                {
                    int x = y<3 ? 5-y : Mathf.Max(2,y-4);
                    Box(x,y,20-x*2,1,Ink);
                    if (y==1) continue;
                    Box(x+1,y,18-x*2,1,glass);
                    if (y<=surface && y>2) Box(x+2,y,16-x*2,1,y==surface ? new Color32(250,173,255,255) : Liquid[grade]);
                }
                Box(5,6,1,3,Color.white); Box(6,9,1,1,Color.white);
                if (grade>0) Box(10,5+shine%3,2,1,Color.white);
                if (grade>1) Box(14,13+shine,1,1,Liquid[grade]);
                if (grade>2) Box(4,14+shine,2,2,new Color32(255,163,253,255));
            }
            else
            {
                var trim = Metals[grade];
                var wood = new Color32(155,67,38,255);
                var light = new Color32(241,137,57,255);
                Box(1,1,18,10,Ink); Box(2,2,16,8,wood); Box(2,7,16,2,light);
                Box(2,2,16,1,trim);
                int lid = open ? 14 : 10;
                Box(1,lid,18,4,Ink); Box(3,lid+4,14,2,Ink);
                Box(2,lid+1,16,2,wood); Box(4,lid+3,12,2,trim);
                Box(5,lid+4,10,1,Color.white);
                foreach (int x in new[]{3,15})
                {
                    Box(x,2,2,7,trim); Box(x,lid+1,2,3,trim); Box(x,7,1,1,Color.white);
                }
                if (open) { Box(3,10,14,4,trim); Box(5,10,10,3,Color.white); }
                Box(7,6,6,6,Ink); Box(8,7,4,4,trim); Box(9,8,2,2,grade>=4?Color.cyan:Ink);
                if (grade==5) for(int x=0;x<5;x++) Box(5+x*2,lid+3,2,1,Color.HSVToRGB((x+shine)/8f,.75f,1));
                if (grade>=2 && shine!=0)
                {
                    int x = shine==1?1:18;
                    Box(x-1,15,3,1,trim); Box(x,14,1,3,Color.white);
                }
            }
        }
    }
}
