using UnityEngine;
using UnityEngine.UI;

namespace PokeChess.Client.UI
{
    // One non-interactive mesh for the backdrop, table and medals. Coordinates use the
    // same 1280x720 logical canvas as the result labels, measured from the upper left.
    [RequireComponent(typeof(CanvasRenderer))]
    internal sealed class FinalStandingsGraphic : MaskableGraphic
    {
        internal const int RowHeight = 67;
        internal const int FirstRow = 113;
        internal static readonly Color32 Ink = new Color32(12,25,54,255);
        private int count, ownRow;

        public void Show(int rows, int own)
        {
            count = rows;
            ownRow = own;
            SetVerticesDirty();
        }

        protected override void OnPopulateMesh(VertexHelper mesh)
        {
            mesh.Clear();
            var bounds = rectTransform.rect;
            float left = 640 + bounds.xMin, top = 360 - bounds.yMax;
            void Vertex(float x,float y,Color32 tint) =>
                mesh.AddVert(new Vector3(x-640,360-y),tint,Vector2.zero);

            void Quad(float x,float y,float w,float h,Color32 a,Color32 b,float skew=0)
            {
                int start = mesh.currentVertCount;
                Vertex(x,y,a); Vertex(x+w,y,a);
                Vertex(x+w+skew,y+h,b); Vertex(x+skew,y+h,b);
                mesh.AddTriangle(start,start+1,start+2);
                mesh.AddTriangle(start,start+2,start+3);
            }

            void Panel(int x,int y,int w,int h,uint rgb,int cut = 0)
            {
                Color32 tint = new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
                if (cut == 0) { Quad(x,y,w,h,tint,tint); return; }
                int start = mesh.currentVertCount;
                Vertex(x+cut,y,tint); Vertex(x+w-cut,y,tint);
                Vertex(x+w,y+cut,tint); Vertex(x+w,y+h-cut,tint);
                Vertex(x+w-cut,y+h,tint); Vertex(x+cut,y+h,tint);
                Vertex(x,y+h-cut,tint); Vertex(x,y+cut,tint);
                for (int j=1;j<7;j++) mesh.AddTriangle(start,start+j,start+j+1);
            }

            Quad(left,top,bounds.width,bounds.height,new Color32(22,70,130,255),new Color32(7,27,60,255));
            var stripe = new Color32(148,220,255,8);
            float shift = bounds.height*.65f;
            for (float x=left-24;x<left+bounds.width+shift;x+=24)
                Quad(x,top,9,bounds.height,stripe,stripe,-shift);

            // Two faint ball outlines at opposite corners of the backdrop.
            void Watermark(float x, float y)
            {
                var tint = new Color32(121,204,255,28);
                void Ring(float radius)
                {
                    const int segments = 80;
                    int start = mesh.currentVertCount;
                    for (int i=0;i<=segments;i++)
                    {
                        float angle = 2*Mathf.PI*i/segments;
                        float dx = Mathf.Cos(angle), dy = Mathf.Sin(angle);
                        Vertex(x+dx*(radius-9),y+dy*(radius-9),tint);
                        Vertex(x+dx*(radius+9),y+dy*(radius+9),tint);
                        if (i==0) continue;
                        int k = start + i*2;
                        mesh.AddTriangle(k-2,k-1,k);
                        mesh.AddTriangle(k,k-1,k+1);
                    }
                }
                Ring(144);
                Ring(41);
                for (int side=-1;side<=1;side+=2)
                {
                    int start = mesh.currentVertCount;
                    void Point(float a,float b) => Vertex(x+side*(.913f*a+.408f*b),y+side*(.913f*b-.408f*a),tint);
                    Point(49,-9); Point(135,-9); Point(135,9); Point(49,9);
                    mesh.AddTriangle(start,start+1,start+2);
                    mesh.AddTriangle(start,start+2,start+3);
                }
            }
            Watermark(27,43);
            Watermark(1260,692);

            int shorter = (8-count)*RowHeight;
            int dy = shorter/2;
            Panel(37,23+dy,1206,612-shorter,0x05142f,15);
            Panel(40,25+dy,1200,605-shorter,0x9fb6db,13);
            Panel(40,25+dy,1200,601-shorter,0xffffff,13);
            Panel(44,29+dy,1192,593-shorter,0x0c1936,10);
            Panel(46,31+dy,1188,589-shorter,0xd9e6f5,8);
            Panel(46,31+dy,1188,48,0x102849,8);
            Quad(47,38+dy,1186,39,new Color32(32,69,120,255),new Color32(16,40,73,255));
            Panel(46,77+dy,1188,2,0x62d6ff);
            for (int i=0;i<count;i++)
            {
                int y = FirstRow+i*RowHeight+dy;
                bool mine = i == ownRow;
                if (mine)
                {
                    Panel(47,y-34,1186,68,0x0078cb,8);
                    Panel(49,y-32,1182,64,0x05e5ff,7);
                    Panel(51,y-30,1178,60,0xd8f6ff,6);
                    Panel(269,y-11,32,23,0x035ebb,5);
                }
                else Panel(48,y-33,1184,66,i%2==0?0xfbfcffu:0xeff4fcu,i==count-1?6:0);
                uint divider = mine ? 0x8ed3ecu : 0xd3deedu;
                Panel(130,y-18,1,36,divider);
                Panel(312,y-18,1,36,divider);
                Panel(588,y-18,1,36,divider);
                uint medal = i==0 ? 0xffc438u : i==1 ? 0xbbcee3u : i==2 ? 0xeb955du : 0xe0e8f2u;
                Panel(71,y-17,36,34,i<3?0x0c1936u:0xbfcee0u,8);
                Panel(73,y-15,32,30,medal,7);
                Panel(77,y-14,24,3,0xffffff,1);
            }
        }
    }
}
